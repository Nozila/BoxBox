using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// One normalized hand landmark (21 per hand, MediaPipe topology: 0 wrist, 1-4 thumb, 5-8 index, 9-12 middle, 13-16 ring, 17-20 pinky).
    public struct HandPoint
    {
        public float X, Y, Z;
        public HandPoint(float x, float y, float z) { X = x; Y = y; Z = z; }
    }

    /// One timestamped frame containing one or two hands.
    public sealed class HandFrame
    {
        public long TimeMs;
        public HandPoint[] Primary;
        public HandPoint[] Secondary;
        public float Confidence = 1f;
        public float SecondaryConfidence = 1f;
    }

    public enum GestureKind
    {
        None,
        Start,
        Point,
        Click,
        DragStart,
        DragMove,
        DragEnd,
        Scroll,
        SwipeLeft,
        SwipeRight,
        Pause,
        Stop,
        Zoom
    }

    /// Output event emitted by the gesture engine.
    public sealed class GestureEvent
    {
        public GestureKind Kind;
        public float X, Y;
        public float DeltaX, DeltaY;
        public float Scale = 1f;
        public long TimeMs;
    }

    /// Pure geometry and kinematics hand gesture recognizer (no camera, no ML model).
    /// Includes adaptive tremor filtering, minimum hold times, cooldowns, edge/jump rejection,
    /// and two-hand zoom.
    public sealed class GestureEngine
    {
        // Filtering and safety thresholds
        const float MinConfidence = 0.6f;
        const float EdgeMargin = 0.04f;
        const float MinHandScale = 0.04f;
        const float TeleportDist = 0.22f;
        const float FaceTopY = 0.26f;

        // One-Euro-like smoothing parameters
        const float FilterMinCutoff = 1.6f;
        const float FilterBeta = 4.0f;

        // Pinch thresholds (normalized by hand scale: wrist -> middle MCP)
        const float PinchCloseRatio = 0.34f;
        const float PinchOpenRatio = 0.48f;
        const long ClickMinMs = 70;
        const long ClickMaxMs = 320;
        const float DragMoveDist = 0.035f;

        // Pose hold durations (ms)
        const long StartHoldMs = 450;
        const long PauseHoldMs = 600;
        const long StopHoldMs = 500;
        const float SteadySpeed = 0.22f; // normalized units/sec

        // Cooldowns (ms)
        const long CooldownClickMs = 250;
        const long CooldownDragMs = 200;
        const long CooldownStartMs = 350;
        const long CooldownPauseMs = 450;
        const long CooldownStopMs = 400;
        const long CooldownSwipeMs = 500;

        // Scroll & swipe thresholds
        const float ScrollDeadzone = 0.008f;
        const float SwipeMinDist = 0.22f;
        const long SwipeMinMs = 120;
        const long SwipeMaxMs = 450;

        // Two-hand zoom
        const float ZoomDeadzone = 0.02f;

        public bool Active { get; private set; }
        public bool Paused { get; private set; }

        HandPoint[] filtered;
        bool hasFiltered;
        long lastTimeMs = -1;
        long cooldownUntil;

        // Motion history for tremor and swipe detection
        sealed class Sample { public long T; public float X, Y, Pinch; }
        readonly Queue<Sample> history = new Queue<Sample>();
        readonly Queue<Sample> swipeTrail = new Queue<Sample>();

        // Hold state
        enum Pose { None, OpenPalm, Fist, Point, TwoFingers }
        Pose holdPose = Pose.None;
        long holdStartMs = -1;
        bool holdFired;

        // Pinch / drag state
        bool pinching;
        bool dragging;
        bool pinchSawUnstable;
        long pinchStartMs;
        float pinchStartX, pinchStartY;
        float pinchStartPalmX, pinchStartPalmY;
        float dragLastX, dragLastY;

        // Scroll state
        bool scrolling;
        float scrollLastX, scrollLastY;

        // Two-hand zoom state
        float lastZoomDist = -1f;
        float lastZoomMidX, lastZoomMidY;

        public void Reset()
        {
            Active = false;
            Paused = false;
            ClearTracking();
            cooldownUntil = 0;
        }

        void ClearTracking()
        {
            hasFiltered = false;
            filtered = null;
            lastTimeMs = -1;
            history.Clear();
            swipeTrail.Clear();
            holdPose = Pose.None;
            holdStartMs = -1;
            holdFired = false;
            pinching = false;
            dragging = false;
            pinchSawUnstable = false;
            scrolling = false;
            lastZoomDist = -1f;
        }

        static float Dist2(HandPoint a, HandPoint b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        static HandPoint Palm(HandPoint[] h)
        {
            return new HandPoint(
                (h[0].X + h[5].X + h[9].X + h[13].X + h[17].X) / 5f,
                (h[0].Y + h[5].Y + h[9].Y + h[13].Y + h[17].Y) / 5f,
                (h[0].Z + h[5].Z + h[9].Z + h[13].Z + h[17].Z) / 5f);
        }

        static bool ValidPoints(HandPoint[] h, float conf)
        {
            if (h == null || h.Length != 21 || conf < MinConfidence) return false;
            for (int i = 0; i < 21; i++)
            {
                if (float.IsNaN(h[i].X) || float.IsNaN(h[i].Y) || float.IsNaN(h[i].Z) ||
                    float.IsInfinity(h[i].X) || float.IsInfinity(h[i].Y) || float.IsInfinity(h[i].Z))
                    return false;
            }
            return true;
        }

        static bool InsideFrame(HandPoint[] h)
        {
            int[] check = { 0, 4, 8, 12, 16, 20 };
            for (int i = 0; i < check.Length; i++)
            {
                HandPoint p = h[check[i]];
                if (p.X < EdgeMargin || p.X > 1f - EdgeMargin || p.Y < EdgeMargin || p.Y > 1f - EdgeMargin)
                    return false;
            }
            return true;
        }

        static bool FingerExtended(HandPoint[] h, int mcp, int pip, int tip)
        {
            float scale = Dist2(h[0], h[9]);
            if (scale < MinHandScale) return false;
            float tipToWrist = Dist2(h[tip], h[0]);
            float pipToWrist = Dist2(h[pip], h[0]);
            float mcpToWrist = Dist2(h[mcp], h[0]);
            return tipToWrist > pipToWrist + scale * 0.14f && tipToWrist > mcpToWrist + scale * 0.30f;
        }

        static bool ThumbExtended(HandPoint[] h)
        {
            float scale = Dist2(h[0], h[9]);
            if (scale < MinHandScale) return false;
            return Dist2(h[4], h[17]) > Dist2(h[2], h[17]) + scale * 0.18f &&
                   Dist2(h[4], h[5]) > scale * 0.35f;
        }

        static Pose ClassifyPose(HandPoint[] h)
        {
            bool thumb = ThumbExtended(h);
            bool idx = FingerExtended(h, 5, 6, 8);
            bool mid = FingerExtended(h, 9, 10, 12);
            bool ring = FingerExtended(h, 13, 14, 16);
            bool pinky = FingerExtended(h, 17, 18, 20);

            if (thumb && idx && mid && ring && pinky) return Pose.OpenPalm;
            if (!idx && !mid && !ring && !pinky)
            {
                float scale = Dist2(h[0], h[9]);
                bool allCurled = Dist2(h[8], h[0]) < scale * 1.15f &&
                                 Dist2(h[12], h[0]) < scale * 1.15f &&
                                 Dist2(h[16], h[0]) < scale * 1.10f &&
                                 Dist2(h[20], h[0]) < scale * 1.05f;
                if (allCurled) return Pose.Fist;
            }
            if (idx && !mid && !ring && !pinky) return Pose.Point;
            if (idx && mid && !ring && !pinky) return Pose.TwoFingers;
            return Pose.None;
        }

        HandPoint[] Smooth(HandPoint[] raw, float dtSec)
        {
            if (!hasFiltered || dtSec <= 0f || dtSec > 0.5f)
            {
                HandPoint[] copy = new HandPoint[21];
                Array.Copy(raw, copy, 21);
                filtered = copy;
                hasFiltered = true;
                return filtered;
            }
            for (int i = 0; i < 21; i++)
            {
                float dx = raw[i].X - filtered[i].X;
                float dy = raw[i].Y - filtered[i].Y;
                float dz = raw[i].Z - filtered[i].Z;
                float speed = (float)Math.Sqrt(dx * dx + dy * dy) / dtSec;
                float cutoff = FilterMinCutoff + FilterBeta * speed;
                float tau = 1f / (2f * (float)Math.PI * cutoff);
                float alpha = 1f / (1f + tau / dtSec);
                filtered[i] = new HandPoint(
                    filtered[i].X + alpha * dx,
                    filtered[i].Y + alpha * dy,
                    filtered[i].Z + alpha * dz);
            }
            return filtered;
        }

        bool IsTrembling(out float speedOut)
        {
            speedOut = 0f;
            if (history.Count < 4) return false;
            Sample[] arr = history.ToArray();
            long span = arr[arr.Length - 1].T - arr[0].T;
            if (span <= 0) return false;

            float netDx = arr[arr.Length - 1].X - arr[0].X;
            float netDy = arr[arr.Length - 1].Y - arr[0].Y;
            float netDist = (float)Math.Sqrt(netDx * netDx + netDy * netDy);
            speedOut = netDist / (span / 1000f);

            int revX = 0, revY = 0, revP = 0;
            float prevDx = 0f, prevDy = 0f, prevDp = 0f;
            float pathLen = 0f;
            for (int i = 1; i < arr.Length; i++)
            {
                float dx = arr[i].X - arr[i - 1].X;
                float dy = arr[i].Y - arr[i - 1].Y;
                float dp = arr[i].Pinch - arr[i - 1].Pinch;
                pathLen += (float)Math.Sqrt(dx * dx + dy * dy);
                if (Math.Abs(dx) > 0.002f)
                {
                    if (prevDx != 0f && Math.Sign(dx) != Math.Sign(prevDx)) revX++;
                    prevDx = dx;
                }
                if (Math.Abs(dy) > 0.002f)
                {
                    if (prevDy != 0f && Math.Sign(dy) != Math.Sign(prevDy)) revY++;
                    prevDy = dy;
                }
                if (Math.Abs(dp) > 0.02f)
                {
                    if (prevDp != 0f && Math.Sign(dp) != Math.Sign(prevDp)) revP++;
                    prevDp = dp;
                }
            }
            bool highReversals = revX >= 3 || revY >= 3 || revP >= 3;
            bool erraticPath = pathLen > 0.04f && pathLen > netDist * 3.0f;
            return highReversals || erraticPath;
        }

        /// Processes one frame and returns the detected gesture (GestureKind.None when idle or filtered).
        public GestureEvent Process(HandFrame frame)
        {
            if (frame == null) return None(0);
            long t = frame.TimeMs;
            if (lastTimeMs >= 0 && t < lastTimeMs) return None(t);

            bool primaryOk = ValidPoints(frame.Primary, frame.Confidence) && InsideFrame(frame.Primary);
            if (!primaryOk)
            {
                bool wasDragging = dragging;
                float lx = dragLastX, ly = dragLastY;
                ClearTracking();
                if (wasDragging) return new GestureEvent { Kind = GestureKind.DragEnd, X = lx, Y = ly, TimeMs = t };
                return None(t);
            }

            float dtSec = lastTimeMs < 0 ? 0.033f : (t - lastTimeMs) / 1000f;
            if (lastTimeMs >= 0 && dtSec > 0.5f)
            {
                bool wasDragging = dragging;
                float lx = dragLastX, ly = dragLastY;
                ClearTracking();
                dtSec = 0.033f;
                if (wasDragging) return new GestureEvent { Kind = GestureKind.DragEnd, X = lx, Y = ly, TimeMs = t };
            }
            HandPoint rawPalm = Palm(frame.Primary);
            if (hasFiltered && dtSec < 0.1f && Dist2(rawPalm, Palm(filtered)) > TeleportDist)
            {
                bool wasDragging = dragging;
                float lx = dragLastX, ly = dragLastY;
                ClearTracking();
                lastTimeMs = t;
                Smooth(frame.Primary, 0.033f);
                if (wasDragging) return new GestureEvent { Kind = GestureKind.DragEnd, X = lx, Y = ly, TimeMs = t };
                return None(t);
            }

            lastTimeMs = t;
            HandPoint[] h = Smooth(frame.Primary, dtSec);
            HandPoint palm = Palm(h);
            float scale = Dist2(h[0], h[9]);
            if (scale < MinHandScale) return None(t);

            // Use raw pinch ratio so smoothing lag never eats brief valid clicks.
            float rawScale = Math.Max(MinHandScale, Dist2(frame.Primary[0], frame.Primary[9]));
            float rawPinch = Dist2(frame.Primary[4], frame.Primary[8]) / rawScale;
            float pinchRatio = rawPinch;

            // Keep short sliding window (~300 ms) for tremor detection using RAW signal so high-frequency jitter is caught.
            history.Enqueue(new Sample { T = t, X = rawPalm.X, Y = rawPalm.Y, Pinch = rawPinch });
            while (history.Count > 10 || (history.Count > 0 && t - history.Peek().T > 320)) history.Dequeue();

            float speed;
            bool trembling = IsTrembling(out speed);
            bool nearFace = palm.Y < FaceTopY && trembling;

            // Two-hand zoom takes priority when both hands are visible and active.
            if (Active && !Paused && ValidPoints(frame.Secondary, frame.SecondaryConfidence) && InsideFrame(frame.Secondary))
            {
                HandPoint p2 = Palm(frame.Secondary);
                float d = Dist2(palm, p2);
                float mx = (palm.X + p2.X) * 0.5f;
                float my = (palm.Y + p2.Y) * 0.5f;
                if (lastZoomDist > 0.05f && d > 0.05f)
                {
                    float ratio = d / lastZoomDist;
                    if (Math.Abs(ratio - 1f) >= ZoomDeadzone)
                    {
                        lastZoomDist = d;
                        lastZoomMidX = mx; lastZoomMidY = my;
                        pinching = false; dragging = false; scrolling = false;
                        return new GestureEvent { Kind = GestureKind.Zoom, X = mx, Y = my, Scale = ratio, TimeMs = t };
                    }
                }
                else
                {
                    lastZoomDist = d;
                    lastZoomMidX = mx; lastZoomMidY = my;
                }
                return None(t);
            }
            else
            {
                lastZoomDist = -1f;
            }

            // Classify smoothed and raw poses early so a closed fist is never misread as a pinch.
            Pose pose = ClassifyPose(h);
            Pose rawPose = ClassifyPose(frame.Primary);

            // Pinch / Click / Drag tracking (only while active and not paused)
            if (Active && !Paused)
            {
                float tipX = (h[4].X + h[8].X) * 0.5f;
                float tipY = (h[4].Y + h[8].Y) * 0.5f;

                if (pinching)
                {
                    if (trembling || nearFace) pinchSawUnstable = true;
                    float moved = (float)Math.Sqrt((palm.X - pinchStartPalmX) * (palm.X - pinchStartPalmX) + (palm.Y - pinchStartPalmY) * (palm.Y - pinchStartPalmY));
                    if (pinchRatio > PinchOpenRatio)
                    {
                        long held = t - pinchStartMs;
                        bool wasDrag = dragging;
                        bool unstable = pinchSawUnstable;
                        pinching = false; dragging = false; pinchSawUnstable = false;
                        if (wasDrag)
                        {
                            cooldownUntil = t + CooldownDragMs;
                            return new GestureEvent { Kind = GestureKind.DragEnd, X = tipX, Y = tipY, TimeMs = t };
                        }
                        if (!unstable && t >= cooldownUntil && held >= ClickMinMs && held < ClickMaxMs && moved < DragMoveDist)
                        {
                            cooldownUntil = t + CooldownClickMs;
                            return new GestureEvent { Kind = GestureKind.Click, X = pinchStartX, Y = pinchStartY, TimeMs = t };
                        }
                        return None(t);
                    }
                    if (!dragging && !pinchSawUnstable && ((t - pinchStartMs) >= ClickMaxMs || moved >= DragMoveDist))
                    {
                        dragging = true;
                        dragLastX = tipX; dragLastY = tipY;
                        return new GestureEvent { Kind = GestureKind.DragStart, X = tipX, Y = tipY, TimeMs = t };
                    }
                    if (dragging)
                    {
                        float dx = tipX - dragLastX, dy = tipY - dragLastY;
                        dragLastX = tipX; dragLastY = tipY;
                        return new GestureEvent { Kind = GestureKind.DragMove, X = tipX, Y = tipY, DeltaX = dx, DeltaY = dy, TimeMs = t };
                    }
                    return None(t);
                }
                else if (t >= cooldownUntil && pinchRatio < PinchCloseRatio && !trembling && !nearFace && pose != Pose.Fist && rawPose != Pose.Fist)
                {
                    pinching = true;
                    dragging = false;
                    pinchSawUnstable = false;
                    pinchStartMs = t;
                    pinchStartX = tipX;
                    pinchStartY = tipY;
                    pinchStartPalmX = palm.X;
                    pinchStartPalmY = palm.Y;
                    dragLastX = tipX;
                    dragLastY = tipY;
                    scrolling = false;
                    holdPose = Pose.None; holdStartMs = -1; holdFired = false;
                    swipeTrail.Clear();
                    return None(t);
                }
            }

            // Swipe tracking (open palm sweeping quickly left or right while active)
            if (Active && !Paused && pose == Pose.OpenPalm)
            {
                swipeTrail.Enqueue(new Sample { T = t, X = palm.X, Y = palm.Y });
                while (swipeTrail.Count > 0 && t - swipeTrail.Peek().T > SwipeMaxMs) swipeTrail.Dequeue();
                if (t >= cooldownUntil && swipeTrail.Count >= 2)
                {
                    Sample first = swipeTrail.Peek();
                    long dt = t - first.T;
                    if (dt >= SwipeMinMs && dt <= SwipeMaxMs)
                    {
                        float dx = palm.X - first.X;
                        float dy = palm.Y - first.Y;
                        if (Math.Abs(dx) >= SwipeMinDist && Math.Abs(dx) > Math.Abs(dy) * 2.0f)
                        {
                            swipeTrail.Clear();
                            holdPose = Pose.None; holdStartMs = -1; holdFired = false;
                            cooldownUntil = t + CooldownSwipeMs;
                            return new GestureEvent
                            {
                                Kind = dx > 0f ? GestureKind.SwipeRight : GestureKind.SwipeLeft,
                                X = palm.X,
                                Y = palm.Y,
                                DeltaX = dx,
                                DeltaY = dy,
                                TimeMs = t
                            };
                        }
                    }
                }
            }
            else
            {
                swipeTrail.Clear();
            }

            // Static hold gestures: Start (open palm when idle/paused), Pause (open palm when active), Stop (fist)
            if (pose != holdPose)
            {
                holdPose = pose;
                holdStartMs = t;
                holdFired = false;
            }
            if (t >= cooldownUntil && !trembling && speed < SteadySpeed && !holdFired)
            {
                long held = t - holdStartMs;
                if (pose == Pose.OpenPalm)
                {
                    if ((!Active || Paused) && held >= StartHoldMs)
                    {
                        Active = true;
                        Paused = false;
                        holdFired = true;
                        cooldownUntil = t + CooldownStartMs;
                        return new GestureEvent { Kind = GestureKind.Start, X = palm.X, Y = palm.Y, TimeMs = t };
                    }
                    if (Active && !Paused && held >= PauseHoldMs)
                    {
                        Paused = true;
                        holdFired = true;
                        cooldownUntil = t + CooldownPauseMs;
                        return new GestureEvent { Kind = GestureKind.Pause, X = palm.X, Y = palm.Y, TimeMs = t };
                    }
                }
                else if (pose == Pose.Fist && Active && held >= StopHoldMs)
                {
                    Active = false;
                    Paused = false;
                    holdFired = true;
                    cooldownUntil = t + CooldownStopMs;
                    return new GestureEvent { Kind = GestureKind.Stop, X = palm.X, Y = palm.Y, TimeMs = t };
                }
            }
            else if (trembling || speed >= SteadySpeed)
            {
                holdStartMs = t;
            }

            // Continuous active gestures: Scroll (two fingers) and Point (index only)
            if (Active && !Paused && t >= cooldownUntil)
            {
                if (pose == Pose.TwoFingers)
                {
                    float sx = (h[8].X + h[12].X) * 0.5f;
                    float sy = (h[8].Y + h[12].Y) * 0.5f;
                    if (!scrolling)
                    {
                        scrolling = true;
                        scrollLastX = sx; scrollLastY = sy;
                        return None(t);
                    }
                    float dx = sx - scrollLastX, dy = sy - scrollLastY;
                    if (Math.Abs(dx) >= ScrollDeadzone || Math.Abs(dy) >= ScrollDeadzone)
                    {
                        scrollLastX = sx; scrollLastY = sy;
                        return new GestureEvent { Kind = GestureKind.Scroll, X = sx, Y = sy, DeltaX = dx, DeltaY = dy, TimeMs = t };
                    }
                    return None(t);
                }
                scrolling = false;

                if (pose == Pose.Point)
                {
                    return new GestureEvent { Kind = GestureKind.Point, X = h[8].X, Y = h[8].Y, TimeMs = t };
                }
            }
            else
            {
                scrolling = false;
            }

            return None(t);
        }

        static GestureEvent None(long t) { return new GestureEvent { Kind = GestureKind.None, TimeMs = t }; }
    }
}

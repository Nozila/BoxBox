using System;
using System.Collections.Generic;

namespace BoxBox
{
    static partial class Tests
    {
        // Synthetic 21-point hand builders centered at (cx, cy)
        static HandPoint[] BaseHand(float cx, float cy)
        {
            HandPoint[] p = new HandPoint[21];
            p[0] = new HandPoint(cx, cy + 0.14f, 0f);       // wrist
            p[1] = new HandPoint(cx - 0.04f, cy + 0.10f, 0f);
            p[2] = new HandPoint(cx - 0.07f, cy + 0.05f, 0f);
            p[3] = new HandPoint(cx - 0.09f, cy + 0.01f, 0f);
            p[4] = new HandPoint(cx - 0.12f, cy - 0.03f, 0f); // thumb tip

            p[5] = new HandPoint(cx - 0.04f, cy + 0.02f, 0f);
            p[6] = new HandPoint(cx - 0.04f, cy - 0.04f, 0f);
            p[7] = new HandPoint(cx - 0.04f, cy - 0.09f, 0f);
            p[8] = new HandPoint(cx - 0.04f, cy - 0.13f, 0f); // index tip

            p[9] = new HandPoint(cx, cy + 0.01f, 0f);
            p[10] = new HandPoint(cx, cy - 0.05f, 0f);
            p[11] = new HandPoint(cx, cy - 0.10f, 0f);
            p[12] = new HandPoint(cx, cy - 0.15f, 0f);        // middle tip

            p[13] = new HandPoint(cx + 0.04f, cy + 0.02f, 0f);
            p[14] = new HandPoint(cx + 0.04f, cy - 0.04f, 0f);
            p[15] = new HandPoint(cx + 0.04f, cy - 0.09f, 0f);
            p[16] = new HandPoint(cx + 0.04f, cy - 0.13f, 0f); // ring tip

            p[17] = new HandPoint(cx + 0.07f, cy + 0.04f, 0f);
            p[18] = new HandPoint(cx + 0.07f, cy - 0.01f, 0f);
            p[19] = new HandPoint(cx + 0.07f, cy - 0.05f, 0f);
            p[20] = new HandPoint(cx + 0.07f, cy - 0.09f, 0f); // pinky tip
            return p;
        }

        static HandPoint[] CurlFinger(HandPoint[] p, int mcp, int pip, int dip, int tip)
        {
            p[pip] = new HandPoint(p[mcp].X, p[mcp].Y - 0.01f, 0.01f);
            p[dip] = new HandPoint(p[mcp].X, p[mcp].Y + 0.02f, 0.02f);
            p[tip] = new HandPoint(p[mcp].X, p[mcp].Y + 0.05f, 0.02f);
            return p;
        }

        static HandPoint[] HandOpen(float cx, float cy) { return BaseHand(cx, cy); }

        static HandPoint[] HandFist(float cx, float cy)
        {
            HandPoint[] p = BaseHand(cx, cy);
            p[4] = new HandPoint(cx - 0.02f, cy + 0.04f, 0.02f);
            CurlFinger(p, 5, 6, 7, 8);
            CurlFinger(p, 9, 10, 11, 12);
            CurlFinger(p, 13, 14, 15, 16);
            CurlFinger(p, 17, 18, 19, 20);
            return p;
        }

        static HandPoint[] HandPointing(float cx, float cy)
        {
            HandPoint[] p = BaseHand(cx, cy);
            p[4] = new HandPoint(cx - 0.02f, cy + 0.04f, 0.02f);
            CurlFinger(p, 9, 10, 11, 12);
            CurlFinger(p, 13, 14, 15, 16);
            CurlFinger(p, 17, 18, 19, 20);
            return p;
        }

        static HandPoint[] HandTwoFingers(float cx, float cy)
        {
            HandPoint[] p = BaseHand(cx, cy);
            p[4] = new HandPoint(cx - 0.02f, cy + 0.04f, 0.02f);
            CurlFinger(p, 13, 14, 15, 16);
            CurlFinger(p, 17, 18, 19, 20);
            return p;
        }

        static HandPoint[] HandPinch(float cx, float cy, bool closed)
        {
            HandPoint[] p = BaseHand(cx, cy);
            CurlFinger(p, 9, 10, 11, 12);
            CurlFinger(p, 13, 14, 15, 16);
            CurlFinger(p, 17, 18, 19, 20);
            if (closed)
            {
                p[4] = new HandPoint(cx - 0.03f, cy - 0.06f, 0f);
                p[8] = new HandPoint(cx - 0.03f, cy - 0.07f, 0f);
            }
            else
            {
                p[4] = new HandPoint(cx - 0.09f, cy + 0.02f, 0f);
                p[8] = new HandPoint(cx - 0.03f, cy - 0.13f, 0f);
            }
            return p;
        }

        static void Gestures_()
        {
            GestureEngine g = new GestureEngine();

            // Malformed inputs never crash
            Check("quadro nulo ou incompleto não derruba",
                g.Process(null).Kind == GestureKind.None &&
                g.Process(new HandFrame { TimeMs = 10, Primary = new HandPoint[5] }).Kind == GestureKind.None);

            // 1. Open hand held steady starts tracking (short hold does not trigger)
            long t = 0;
            bool earlyStart = false, started = false;
            for (int i = 0; i < 10; i++, t += 30)
                if (g.Process(new HandFrame { TimeMs = t, Primary = HandOpen(0.5f, 0.5f) }).Kind == GestureKind.Start) earlyStart = true;
            for (int i = 0; i < 12; i++, t += 30)
                if (g.Process(new HandFrame { TimeMs = t, Primary = HandOpen(0.5f, 0.5f) }).Kind == GestureKind.Start) started = true;
            Check("mão aberta parada inicia só depois do tempo mínimo", !earlyStart && started && g.Active);

            // Wait past cooldown and switch pose so Start doesn't turn into Pause immediately
            t += 500;
            // 2. Point
            GestureEvent pt = g.Process(new HandFrame { TimeMs = t, Primary = HandPointing(0.5f, 0.5f) });
            Check("dedo indicador aponta", pt.Kind == GestureKind.Point);

            // 3. Quick pinch click + cooldown blocks immediate second noise click
            t += 100;
            g.Process(new HandFrame { TimeMs = t, Primary = HandPinch(0.5f, 0.5f, false) });
            t += 40;
            g.Process(new HandFrame { TimeMs = t, Primary = HandPinch(0.5f, 0.5f, true) });
            t += 120;
            g.Process(new HandFrame { TimeMs = t, Primary = HandPinch(0.5f, 0.5f, true) });
            t += 40;
            GestureEvent click = g.Process(new HandFrame { TimeMs = t, Primary = HandPinch(0.5f, 0.5f, false) });
            // Immediate second pinch inside cooldown
            t += 20; g.Process(new HandFrame { TimeMs = t, Primary = HandPinch(0.5f, 0.5f, true) });
            t += 80; g.Process(new HandFrame { TimeMs = t, Primary = HandPinch(0.5f, 0.5f, true) });
            t += 20; GestureEvent blocked = g.Process(new HandFrame { TimeMs = t, Primary = HandPinch(0.5f, 0.5f, false) });
            Check("pinça rápida clica e descanso bloqueia clique duplo acidental", click.Kind == GestureKind.Click && blocked.Kind == GestureKind.None);

            // 4. Held pinch + move emits DragStart, DragMove, DragEnd (no Click)
            t += 400;
            bool dragStart = false, dragMove = false, dragEnd = false, dragClicked = false;
            g.Process(new HandFrame { TimeMs = t, Primary = HandPinch(0.5f, 0.5f, true) });
            for (int i = 1; i <= 10; i++)
            {
                t += 45;
                GestureEvent e = g.Process(new HandFrame { TimeMs = t, Primary = HandPinch(0.5f + i * 0.015f, 0.5f, true) });
                if (e.Kind == GestureKind.DragStart) dragStart = true;
                if (e.Kind == GestureKind.DragMove) dragMove = true;
                if (e.Kind == GestureKind.Click) dragClicked = true;
            }
            t += 40;
            GestureEvent de = g.Process(new HandFrame { TimeMs = t, Primary = HandPinch(0.65f, 0.5f, false) });
            if (de.Kind == GestureKind.DragEnd) dragEnd = true;
            Check("pinça segurada arrasta sem clicar", dragStart && dragMove && dragEnd && !dragClicked);

            // 5. Two fingers scroll
            t += 400;
            g.Process(new HandFrame { TimeMs = t, Primary = HandTwoFingers(0.5f, 0.5f) });
            t += 40;
            GestureEvent sc = g.Process(new HandFrame { TimeMs = t, Primary = HandTwoFingers(0.5f, 0.56f) });
            Check("dois dedos movendo geram rolagem", sc.Kind == GestureKind.Scroll && sc.DeltaY > 0f);

            // 6. Swipe right and left
            t += 600;
            bool swRight = false, swLeft = false;
            for (int i = 0; i <= 6; i++, t += 40)
                if (g.Process(new HandFrame { TimeMs = t, Primary = HandOpen(0.25f + i * 0.06f, 0.5f) }).Kind == GestureKind.SwipeRight) swRight = true;
            t += 600;
            for (int i = 0; i <= 6; i++, t += 40)
                if (g.Process(new HandFrame { TimeMs = t, Primary = HandOpen(0.75f - i * 0.06f, 0.5f) }).Kind == GestureKind.SwipeLeft) swLeft = true;
            Check("passar a mão para os lados gera swipe", swRight && swLeft);

            // 7. Two-hand zoom in and out
            t += 600;
            g.Process(new HandFrame { TimeMs = t, Primary = HandOpen(0.38f, 0.5f), Secondary = HandOpen(0.62f, 0.5f) });
            t += 40;
            GestureEvent zIn = g.Process(new HandFrame { TimeMs = t, Primary = HandOpen(0.30f, 0.5f), Secondary = HandOpen(0.70f, 0.5f) });
            t += 40;
            GestureEvent zOut = g.Process(new HandFrame { TimeMs = t, Primary = HandOpen(0.38f, 0.5f), Secondary = HandOpen(0.62f, 0.5f) });
            Check("duas mãos afastando e aproximando fazem zoom", zIn.Kind == GestureKind.Zoom && zIn.Scale > 1f && zOut.Kind == GestureKind.Zoom && zOut.Scale < 1f);

            // 8. Pause with open palm steady while active
            t += 600;
            bool paused = false;
            for (int i = 0; i < 28; i++, t += 30)
                if (g.Process(new HandFrame { TimeMs = t, Primary = HandOpen(0.5f, 0.5f) }).Kind == GestureKind.Pause) paused = true;
            Check("palma aberta parada pausa quando ativo", paused && g.Paused);

            // 9. Resume then Stop with closed fist
            t += 600;
            for (int i = 0; i < 20; i++, t += 30)
                g.Process(new HandFrame { TimeMs = t, Primary = HandOpen(0.5f, 0.5f) });
            t += 500;
            bool stopped = false;
            for (int i = 0; i < 25; i++, t += 30)
                if (g.Process(new HandFrame { TimeMs = t, Primary = HandFist(0.5f, 0.5f) }).Kind == GestureKind.Stop) stopped = true;
            Check("punho fechado para o motor", stopped && !g.Active);

            // 10. NEGATIVE: scratching face near top of frame must NOT click
            g.Reset();
            t = 0;
            for (int i = 0; i < 20; i++, t += 30) g.Process(new HandFrame { TimeMs = t, Primary = HandOpen(0.5f, 0.5f) });
            t += 500;
            bool clickScratch = false;
            for (int i = 0; i < 20; i++, t += 30)
            {
                float jitterX = (i % 2 == 0) ? 0.015f : -0.015f;
                float jitterY = (i % 3 == 0) ? 0.012f : -0.012f;
                GestureEvent e = g.Process(new HandFrame { TimeMs = t, Primary = HandPinch(0.5f + jitterX, 0.19f + jitterY, i % 2 == 0) });
                if (e.Kind == GestureKind.Click) clickScratch = true;
            }
            Check("coçar o rosto não clica", !clickScratch);

            // 11. NEGATIVE: trembling hand around pinch threshold must NOT click
            t += 500;
            bool clickTremor = false;
            for (int i = 0; i < 18; i++, t += 30)
            {
                float jx = (i % 2 == 0) ? 0.01f : -0.01f;
                GestureEvent e = g.Process(new HandFrame { TimeMs = t, Primary = HandPinch(0.5f + jx, 0.5f, i % 2 == 0) });
                if (e.Kind == GestureKind.Click) clickTremor = true;
            }
            Check("mão tremendo não clica", !clickTremor);

            // 12. NEGATIVE: hand leaving frame while pinching must NOT click
            t += 500;
            bool clickExit = false;
            for (int i = 0; i < 10; i++, t += 35)
            {
                float x = 0.78f + i * 0.03f;
                float conf = i < 6 ? 1f : 0.3f;
                GestureEvent e = g.Process(new HandFrame { TimeMs = t, Primary = HandPinch(x, 0.5f, i >= 1 && i <= 4), Confidence = conf });
                if (e.Kind == GestureKind.Click) clickExit = true;
            }
            Check("mão saindo da imagem não clica", !clickExit);
        }
    }
}

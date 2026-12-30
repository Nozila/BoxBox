// The screen turned the right way and in colors a video can have. Each way of writing is a program of its own, compiled when the Box Box is built.
Texture2D seen : register(t0); SamplerState soft : register(s0);
cbuffer How : register(b0) { float4 turn; float2 move; float white; float peak; };
struct Spot { float4 at : SV_Position; float2 uv : TEXCOORD0; };

// One triangle that covers everything; the place on the screen becomes the place on the copy, which Windows gives without turning.
Spot Cover(uint i : SV_VertexID) { Spot s; float2 p = float2((i << 1) & 2, i & 2); s.at = float4(p * float2(2, -2) + float2(-1, 1), 0, 1); s.uv = float2(dot(turn.xy, p), dot(turn.zw, p)) + move; return s; }

float4 Plain(Spot s) : SV_Target { return float4(seen.Sample(soft, s.uv).rgb, 1); }

// HDR to ordinary colors. The copy is linear, with 1 being 80 nits. White of windows and menus stays almost where it was; only what is brighter is squeezed, and all three colors together, so that a flame does not change color. That is what keeps the picture from looking washed out.
float4 Calm(Spot s) : SV_Target
{
    const float knee = 0.75; float3 c = max(0, seen.Sample(soft, s.uv).rgb) * white; float m = max(c.r, max(c.g, c.b)), u = (m - knee) / (1 - knee), top = (peak - knee) / (1 - knee);
    if (u > 0) { float y = u * (1 + u / (top * top)) / (1 + u); c *= (knee + (1 - knee) * min(y, 1)) / m; } c = saturate(c);
    return float4(c <= 0.0031308 ? c * 12.92 : 1.055 * pow(c, 1 / 2.4) - 0.055, 1);
}

// HDR kept as HDR: the wider colors of BT.2020 and the curve of SMPTE ST 2084, in nits.
float3 Curve(float2 uv)
{
    const float3x3 wide = { 0.627404, 0.329283, 0.043313, 0.069097, 0.919540, 0.011362, 0.016391, 0.088013, 0.895595 };
    float3 p = pow(saturate(max(0, mul(wide, seen.Sample(soft, uv).rgb)) * 0.008), 0.1593017578125); return pow((0.8359375 + 18.8515625 * p) / (1 + 18.6875 * p), 78.84375);
}
static const float3 light = { 0.2627, 0.6780, 0.0593 };
// Ten bits kept in the high part of sixteen.
float Luma(Spot s) : SV_Target { return (64 + 876 * dot(Curve(s.uv), light)) * 64 / 65535; }
float2 Chroma(Spot s) : SV_Target { float3 c = Curve(s.uv); float y = dot(c, light); return (512 + 896 * float2((c.b - y) / 1.8814, (c.r - y) / 1.4746)) * 64 / 65535; }

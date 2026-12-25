// A sheet of glass with rounded corners over a picture. Compiled to ps_2_0 so that it also works without a graphics card.
sampler2D back : register(s0);
float4 shape : register(c0);  // width, height, corner radius, width of the bent edge
float4 place : register(c1);  // where the element (with its margin) lies on the picture: x, y, w, h
float4 tint  : register(c2);
float4 lens  : register(c3);  // one pixel on the picture (x, y), bend in pixels, saturation
float4 light : register(c4);  // rim, inner glow, shadow, margin around the sheet
float4 main(float2 uv : TEXCOORD) : COLOR
{
    float2 p = (uv - .5) * (shape.xy + 2 * light.w);
    float2 m = max(abs(p) - shape.xy * .5 + shape.z, 0);
    float far = length(m) + .0001, d = far - shape.z;
    float2 n = m / far * (p < 0 ? -1 : 1);
    float t = saturate(1 + d / shape.w); t *= t;
    float2 at = place.xy + uv * place.zw, off = n * lens.xy * (t * t * lens.z);
    float3 c = float3(tex2D(back, at - off * .86).r, tex2D(back, at - off).g, tex2D(back, at - off * 1.14).b);
    c = lerp(dot(c, float3(.3, .59, .11)), c, lens.w);
    c = lerp(c, tint.rgb, tint.a);
    float facing = dot(n, float2(-.55, -.83));
    c += saturate(1.5 + d) * light.x * (.22 + (facing > 0 ? facing : -.5 * facing)) + t * light.y;
    float inside = saturate(.5 - d), s = saturate(1 - d / light.w);
    float a = max(inside, s * s * light.z * (.7 + .5 * n.y));
    return float4(saturate(c) * inside, a);
}

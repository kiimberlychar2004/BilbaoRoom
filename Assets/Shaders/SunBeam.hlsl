// SunBeam.hlsl
// Shared by SunShaft.shader and SunDust.shader: "is this point inside the beam of sunlight coming
// through the window?" Returns 0 (in shadow) to 1 (in the beam), with soft edges.
//
// How: follow the sun's ray backwards from the point to the window's plane, and check whether it
// lands in one of the two glass panes (not on the frame or the middle bar).
#ifndef BILBAO_SUN_BEAM
#define BILBAO_SUN_BEAM

// rect = (left x, right x, bottom y, top y) of the glass, mullion = (centre x, half width),
// windowZ = the glass plane, sunDir = direction the light travels (into the room, z < 0).
// t returns how far (metres) the light has travelled since the window.
float SunBeam(float3 p, float4 rect, float2 mullion, float windowZ, float3 sunDir, out float t)
{
    t = (p.z - windowZ) / sunDir.z;
    if (t <= 0.0) return 0.0;
    float3 q = p - sunDir * t;                      // where this ray came through the window
    float e = 0.02 + t * 0.012;                     // edges blur further from the window (like real sun)
    float inX = smoothstep(rect.x - e, rect.x + e, q.x) * (1.0 - smoothstep(rect.y - e, rect.y + e, q.x));
    float inY = smoothstep(rect.z - e, rect.z + e, q.y) * (1.0 - smoothstep(rect.w - e, rect.w + e, q.y));
    float bar = smoothstep(mullion.y - e, mullion.y + e, abs(q.x - mullion.x));
    return inX * inY * bar;
}

#endif

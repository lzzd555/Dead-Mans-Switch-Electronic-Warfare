#version 450

layout(location = 0) in vec2 mapPosition;
layout(location = 1) in vec2 maskUv;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _CamoData; // pawn XZ, sweep phase, active camouflage
} u;
layout(set = 2, binding = 1) uniform sampler2D _MainTex;

// The closest of two staggered lattices gives the centre of a flat-topped hexagon.
vec2 hexCenter(vec2 p)
{
    const vec2 pitch = vec2(1.7320508, 1.0);
    // Keep each cell's hash input identical across fragments, especially around (0, 0).
    vec2 a = floor(p / pitch + 0.5) * pitch;
    vec2 b = (floor(p / pitch) + 0.5) * pitch;
    return dot(p - a, p - a) < dot(p - b, p - b) ? a : b;
}

// Tactical cloak: a narrow ice-blue band sweeps diagonally across the fabric.
vec4 cloakSweep(vec2 cell, float edge, float pixel, float seed)
{
    float line = clamp((0.033 - edge) / pixel + 0.5, 0.0, 1.0);
    float glow = exp2(-14.0 * edge);
    float cycle = u._CamoData.z + dot(cell, vec2(0.045, 0.094)) + seed * 0.08;
    float distanceToBand = abs(fract(cycle + 0.5) - 0.5);
    float wave = 1.0 - smoothstep(0.02, 0.26, distanceToBand);
    float glint = 1.0 - smoothstep(0.0, 0.08, distanceToBand);
    float visibility = 0.38 * (0.42 + wave + 0.23 * seed);
    float facet = (0.025 + 0.16 * wave) * (0.25 + seed);
    float alpha = visibility * (facet + 0.16 * glow + 0.66 * line);
    alpha = mix(alpha, 0.09, smoothstep(0.22, 0.52, pixel));
    vec3 ice = mix(vec3(0.04, 0.55, 0.83), vec3(0.32, 0.91, 1.0), wave);
    vec3 color = mix(ice, vec3(0.91, 1.0, 1.0), line * (0.25 + 0.75 * glint));
    return vec4(color, alpha);
}

// Ghost: successive rings radiate from the chest. Each facet opens a smaller hex inside it.
vec4 ghostPulse(vec2 cell, float edge, float pixel, float seed)
{
    vec2 c = abs(cell);
    float ring = max(c.x * 1.1547005, c.y + c.x * 0.5773503);
    float t = fract(u._CamoData.z - ring * 0.235 + seed * 0.04 + 0.08);
    float pulse = 1.0 - smoothstep(0.015, 0.22, abs(fract(t + 0.5) - 0.5));
    float line = clamp((0.045 - edge) / pixel + 0.5, 0.0, 1.0);
    float glow = exp2(-10.0 * edge);
    float echo = clamp((0.019 - abs(0.5 - edge - t * 1.45)) / pixel + 0.5, 0.0, 1.0);
    echo *= smoothstep(0.0, 0.06, t) * (1.0 - smoothstep(0.24, 0.34, t));
    echo *= 1.0 - smoothstep(0.065, 0.18, pixel);

    vec3 violet = mix(vec3(0.44, 0.15, 0.96), vec3(0.86, 0.52, 1.0), pulse);
    float light = line * (0.38 + 0.62 * pulse) + 0.75 * echo;
    vec3 color = mix(violet, vec3(1.0, 0.94, 1.0), min(1.0, light));
    float alpha = 0.12 + 0.08 * seed + 0.24 * pulse + 0.22 * glow + 0.48 * line + 0.46 * echo;
    alpha = mix(alpha, 0.24 + 0.13 * pulse, smoothstep(0.22, 0.52, pixel));
    return vec4(color, min(alpha, 0.94));
}

void main()
{
    float mask = texture(_MainTex, maskUv).a;
    bool ghost = u._CamoData.w > 0.5;
    vec2 p = (mapPosition - u._CamoData.xy) / (ghost ? 0.17 : 0.14);
    float pixel = max(fwidth(p.x), fwidth(p.y));
    // Match the Invisible depth cutout so translucent fabric cannot punch holes in the grid.
    if (mask < 0.035) discard;

    vec2 cell = hexCenter(p);
    vec2 d = abs(p - cell);
    float edge = 0.5 - max(d.y, dot(d, vec2(0.8660254, 0.5)));
    float seed = fract(52.982 * fract(dot(cell, vec2(0.06711, 0.00584))));
    outColor = ghost ? ghostPulse(cell, edge, pixel, seed) : cloakSweep(cell, edge, pixel, seed);
}

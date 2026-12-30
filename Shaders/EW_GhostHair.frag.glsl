#version 450

layout(location = 0) in vec4 vertexColor;
layout(location = 1) in vec2 uv;
layout(location = 0) out vec4 result;
layout(set = 2, binding = 0) uniform MaterialUniforms {
    vec4 _Color;      // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
} material;
layout(set = 2, binding = 1) uniform sampler2D _MainTex;

void main()
{
    vec4 sprite = texture(_MainTex, material._MainTex_ST.xy + uv * material._MainTex_ST.zw);
    float alpha = sprite.a * material._Color.a * vertexColor.a;
    if (alpha < 0.1) discard;

    // The four original sprites use violet for strands and neutral grays for
    // clips, outlines and controllers. Blend at antialiased boundaries only.
    float strands = smoothstep(0.005, 0.11, sprite.b - sprite.g);
    vec3 dye = material._Color.rgb;
    vec3 tint = sprite.b * dye;
    result = vec4(mix(sprite.rgb, tint, strands) * vertexColor.rgb, alpha);
}

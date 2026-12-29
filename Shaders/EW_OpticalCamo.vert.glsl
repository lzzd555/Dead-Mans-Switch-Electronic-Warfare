#version 450

layout(location = 0) in vec3 inPosition; // @vertex Position required
layout(location = 3) in vec4 inUv0; // @vertex TexCoord0 required
layout(push_constant) uniform Push { mat4 modelMatrix; } push;
layout(set = 0, binding = 0) uniform VertexUniforms { mat4 ViewProj; } camera;

layout(location = 0) out vec2 mapPosition;
layout(location = 1) out vec2 maskUv;

void main()
{
    vec4 world = push.modelMatrix * vec4(inPosition, 1.0);
    gl_Position = camera.ViewProj * world;
    mapPosition = world.xz;
    maskUv = vec2(inUv0.x, 1.0 - inUv0.y);
}

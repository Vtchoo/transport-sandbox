shader_type sky;
#include "res://shaders/browser_color.gdshaderinc"
global uniform float winter_daylight;
global uniform vec3 winter_sun;
uniform bool compatibility_output = true;
void sky() {
    vec3 d = normalize(EYEDIR);
    vec3 sun = normalize(winter_sun);
    float h = pow(max(d.y, 0.0), 0.45);
    vec3 color = mix(vec3(0.68, 0.79, 0.86), vec3(0.18, 0.39, 0.64), h);
    float glow = pow(max(dot(d, sun), 0.0), 28.0);
    color += vec3(0.3, 0.22, 0.1) * glow;
    color += vec3(3.0, 2.5, 1.7) * smoothstep(0.99975, 0.9999, dot(d, sun));
    float stars = step(0.9985, fract(sin(dot(floor(d.xz / max(abs(d.y), 0.1) * 500.0), vec2(12.9898,78.233))) * 43758.5453));
    color = mix(vec3(0.008, 0.015, 0.04) + stars * 0.4 * smoothstep(0.0,0.3,d.y), color, winter_daylight);
    // GLES3's sky pass accepts sRGB before its internal linear conversion.
    // https://github.com/godotengine/godot/blob/master/drivers/gles3/shaders/sky.glsl
    vec3 mapped = browser_aces(color);
    COLOR = compatibility_output ? browser_srgb(mapped) : mapped;
}

shader_type spatial;
render_mode cull_disabled;
global uniform float winter_enabled;
global uniform float winter_snow;
uniform sampler2D coverage : filter_linear, repeat_disable;
uniform vec2 coverage_uv = vec2(1.0, 0.0);
void fragment() {
    float cover = texture(coverage, vec2(UV.x * coverage_uv.x + coverage_uv.y, 0.5)).r * winter_snow;
    float grain = fract(sin(dot(floor(UV * vec2(1024.0,32.0)), vec2(12.9898,78.233))) * 43758.5453);
    if (winter_enabled < .5 || cover < .03 || grain > cover * 1.3) discard;
    ALBEDO = vec3(.87,.93,.98) * (.94 + .06 * grain);
    ROUGHNESS = 1.0;
}

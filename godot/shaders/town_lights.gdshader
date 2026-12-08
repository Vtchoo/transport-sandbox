shader_type spatial;
render_mode cull_back;
global uniform float winter_daylight;
uniform vec4 lit_color : source_color = vec4(1.0, 0.76, 0.38, 1.0);
uniform bool bulb = false;
void fragment() {
    float night = 1.0 - smoothstep(0.12, 0.55, winter_daylight);
    ALBEDO = bulb ? mix(vec3(0.65), lit_color.rgb, night) : mix(vec3(0.13, 0.23, 0.27), lit_color.rgb * 0.5, night);
    EMISSION = lit_color.rgb * night * (bulb ? 2.5 : 1.4);
    ROUGHNESS = bulb ? 0.4 : 0.3;
}

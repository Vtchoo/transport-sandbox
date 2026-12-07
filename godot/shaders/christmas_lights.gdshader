shader_type spatial;
render_mode unshaded;
global uniform float winter_enabled;
void fragment() {
    if (winter_enabled < 0.5) discard;
    ALBEDO = COLOR.rgb;
    EMISSION = COLOR.rgb * 2.0;
}

shader_type spatial;
render_mode cull_disabled;
uniform sampler2D foliage : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec3 base_tint = vec3(1.0);
void fragment() {
    vec4 leaf = texture(foliage, UV);
    ALBEDO = leaf.rgb * clamp(COLOR.rgb / base_tint, vec3(0.65), vec3(1.4));
    ALPHA = leaf.a;
    ALPHA_SCISSOR_THRESHOLD = 0.45;
    ROUGHNESS = 1.0;
    // Both sides use the same rounded canopy lighting.
    if (!FRONT_FACING) NORMAL = -NORMAL;
}

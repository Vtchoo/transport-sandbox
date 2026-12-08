shader_type spatial;
render_mode cull_disabled;
uniform bool packaged = false;
uniform float package_count = 1.0;
varying float package_visible;
uniform bool gift_wrap = false;
uniform vec4 gift_colors[8] : source_color;
varying vec3 unit_metadata;
uniform vec4 base_color : source_color;
uniform vec4 profile;
uniform float cargo_length;
uniform float tile_metres = 1.0;
uniform float texture_distance = 250.0;
uniform float detail_distance = 70.0;
uniform float displacement_metres = 0.0;
uniform float normal_strength = 1.0;
uniform bool has_albedo_map = false;
uniform bool has_height_map = false;
uniform bool has_normal_map = false;
uniform sampler2D albedo_map : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D height_map : repeat_enable, filter_linear_mipmap;
uniform sampler2D normal_map : hint_normal, repeat_enable, filter_linear_mipmap;
varying float camera_distance;
varying float lid;
void vertex() {
    float height = clamp(INSTANCE_CUSTOM.r, 0.0, 1.0);
    package_visible = floor(UV2.x * package_count) < max(1.0, ceil(INSTANCE_CUSTOM.g * package_count - 0.00001)) ? 1.0 : 0.0;
    unit_metadata = vec3(UV2.x, floor(UV2.y), fract(UV2.y) * 8.0);
    if (!packaged) {
        float level = VERTEX.y * height;
        VERTEX.x *= mix(profile.z, profile.w, level);
        VERTEX.y = mix(profile.x, profile.y, level);
        VERTEX.z *= cargo_length;
    }
    camera_distance = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
    lid = step(0.9, NORMAL.y);
    if (!packaged) UV = vec2(VERTEX.x, VERTEX.z) / max(tile_metres, 0.01);
    if (has_height_map && lid > 0.5 && camera_distance < detail_distance) {
        // Keep the lid attached to its walls; fade detail rather than popping at the LOD boundary.
        float width = mix(profile.z, profile.w, height);
        float edge = smoothstep(0.0, 0.15, min(width * 0.5 - abs(VERTEX.x), cargo_length * 0.5 - abs(VERTEX.z)));
        VERTEX.y += (textureLod(height_map, UV, 0.0).r - 0.5) * displacement_metres * edge * height * (1.0 - smoothstep(detail_distance * 0.7, detail_distance, camera_distance));
    }
    TANGENT = vec3(1.0, 0.0, 0.0);
    BINORMAL = vec3(0.0, 0.0, 1.0);
}
void fragment() {
    if (packaged && package_visible < 0.5) discard;
    vec3 color = base_color.rgb;
    if (has_albedo_map && camera_distance < texture_distance) {
        float amount = 1.0 - smoothstep(texture_distance * 0.7, texture_distance, camera_distance);
        color = mix(color, texture(albedo_map, UV).rgb, amount);
    }
    if (packaged) {
        int part = int(round(unit_metadata.g));
        if (gift_wrap) {
            color = gift_colors[int(round(unit_metadata.b))].rgb;
            if (part == 1) color = vec3(0.95, 0.68, 0.12);
            // Far LOD paints the ribbon onto the box instead of drawing separate ribbon geometry.
            if (part == 4) {
                vec2 distance_to_center = abs(UV - vec2(0.5));
                float ribbon = 1.0 - smoothstep(0.055, 0.075, min(distance_to_center.x, distance_to_center.y));
                color = mix(color, vec3(0.95, 0.68, 0.12), ribbon);
            }
            // Subtle repeating stars on wrapping paper; the near ribbon is separate geometry.
            vec2 cell = abs(fract(UV * 7.0) - 0.5);
            float star = (1.0 - smoothstep(0.025, 0.045, min(cell.x, cell.y)))
                * (1.0 - smoothstep(0.10, 0.14, max(cell.x, cell.y)));
            if (part == 0) color = mix(color, vec3(0.95, 0.85, 0.62), star * 0.45);
        } else if (part != 4) {
            float grain = sin(UV.x * 48.0 + sin(UV.y * 9.0) * 0.65);
            color *= 0.94 + 0.035 * grain;
            if (part == 2) color *= 0.48;
            if (part == 3) color = vec3(0.12, 0.13, 0.12);
        }
    }
    ALBEDO = color;
    ROUGHNESS = packaged && gift_wrap ? 0.56 : 0.95;
    if (has_normal_map && lid > 0.5 && camera_distance < detail_distance) {
        NORMAL_MAP = texture(normal_map, UV).rgb;
        NORMAL_MAP_DEPTH = normal_strength * (1.0 - smoothstep(detail_distance * 0.7, detail_distance, camera_distance));
    }
    ALPHA = 0.42;
}

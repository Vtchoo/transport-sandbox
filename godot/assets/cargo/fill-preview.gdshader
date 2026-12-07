shader_type spatial;
render_mode cull_disabled;
uniform bool packaged = false;
uniform float package_count = 1.0;
varying float package_visible;
uniform bool gift_wrap = false;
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
    package_visible = floor(COLOR.r * package_count) < ceil(INSTANCE_CUSTOM.g * package_count - 0.00001) ? 1.0 : 0.0;
    float level = VERTEX.y * (packaged ? 1.0 : height);
    VERTEX.x *= mix(profile.z, profile.w, level);
    VERTEX.y = mix(profile.x, profile.y, level);
    VERTEX.z *= cargo_length;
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
    if (gift_wrap) {
        vec2 tile = fract(UV);
        float alternate = mod(floor(UV.x) + floor(UV.y), 2.0);
        color = mix(vec3(0.55,0.015,0.035),vec3(0.015,0.3,0.07),alternate);
        float ribbon = max(1.0-smoothstep(0.055,0.075,abs(tile.x-0.5)),1.0-smoothstep(0.055,0.075,abs(tile.y-0.5)));
        color = mix(color,vec3(0.95,0.68,0.08),ribbon);
    }
    ALBEDO = color;
    ROUGHNESS = 0.95;
    if (has_normal_map && lid > 0.5 && camera_distance < detail_distance) {
        NORMAL_MAP = texture(normal_map, UV).rgb;
        NORMAL_MAP_DEPTH = normal_strength * (1.0 - smoothstep(detail_distance * 0.7, detail_distance, camera_distance));
    }
    ALPHA = 0.42;
}

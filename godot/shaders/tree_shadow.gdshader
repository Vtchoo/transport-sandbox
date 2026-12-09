shader_type spatial;
render_mode unshaded;
uniform float coverage = 1.0;
varying vec3 local_surface;
void vertex() {
    // Mesh-local coordinates keep the pattern attached to the tree across origin shifts.
    local_surface = VERTEX;
}
void fragment() {
    if (coverage < 1.0) {
        vec3 cell = floor(local_surface * 64.0);
        float noise = fract(sin(dot(cell, vec3(127.1, 311.7, 74.7))) * 43758.5453);
        if (noise >= coverage) discard;
    }
    ALBEDO = vec3(0.0);
}

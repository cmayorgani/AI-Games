shader_type canvas_item;

uniform float sweep_angle_deg : hint_range(0.0, 360.0) = 0.0;
uniform float trail_arc_deg : hint_range(5.0, 120.0) = 58.0;
uniform float sweep_opacity : hint_range(0.0, 0.5) = 0.22;
uniform float reduced_motion : hint_range(0.0, 1.0) = 0.0;
uniform vec4 sweep_color : source_color = vec4(0.29, 0.87, 0.50, 1.0);
uniform vec2 center_uv = vec2(0.5, 0.5);
uniform float max_radius_uv : hint_range(0.1, 1.0) = 0.48;

void fragment() {
    vec2 delta = UV - center_uv;
    float dist = length(delta);

    if (dist > max_radius_uv || reduced_motion > 0.5) {
        COLOR = vec4(0.0);
    } else {
        // Ángulo horario desde el Norte (-Y) en [0, 360)
        float pixel_deg = mod(degrees(atan(delta.x, -delta.y)) + 360.0, 360.0);
        // Ángulo detrás del brazo de barrido
        float behind = mod(sweep_angle_deg - pixel_deg + 360.0, 360.0);

        float trail = 0.0;
        if (behind <= trail_arc_deg) {
            float norm = 1.0 - (behind / trail_arc_deg);
            trail = pow(norm, 2.4) * sweep_opacity;
        }

        // Borde brillante del brazo principal
        float beam = smoothstep(2.2, 0.0, behind) * (sweep_opacity * 2.1);

        // Atenuación sutil en el borde del círculo PPI
        float edge_fade = smoothstep(max_radius_uv, max_radius_uv * 0.96, dist);
        float alpha = clamp((trail + beam) * edge_fade, 0.0, 0.55);
        COLOR = vec4(sweep_color.rgb, alpha);
    }
}

shader_type canvas_item;

// Mixes the whole picture toward one color: white when hit, red for an attack that cannot be guarded.
uniform vec4 flash_color : source_color = vec4(1.0);
uniform float amount : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	COLOR.rgb = mix(COLOR.rgb, flash_color.rgb, amount);
}

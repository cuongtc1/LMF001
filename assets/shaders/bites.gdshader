shader_type canvas_item;

// Round bites taken out of a picture from its lower side, where the mouth is.
uniform int bites = 0;
const vec3 BITES[3] = {vec3(0.86, 0.34, 0.27), vec3(0.58, 0.12, 0.30), vec3(0.22, 0.30, 0.36)};

void fragment() {
	COLOR = texture(TEXTURE, UV) * COLOR;
	for (int i = 0; i < bites; i++) {
		vec2 way = UV - BITES[i].xy;
		float edge = BITES[i].z + 0.025 * abs(sin(atan(way.y, way.x) * 5.0)); // the marks of small teeth
		if (length(way) < edge) {
			COLOR.a = 0.0;
		}
	}
}

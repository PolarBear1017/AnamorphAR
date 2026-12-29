"""Export the saved Blender shards for the Unity sunflower puzzle."""
import bpy
import hashlib
import random
import struct
from pathlib import Path

base = Path(__file__).resolve().parents[2]
out = base / "AnamorphAR_program/Assets/Resources/SunflowerPuzzle"
out.mkdir(parents=True, exist_ok=True)
vertices = []
indices = [[], [], []]
objects = sorted((o for o in bpy.context.scene.objects if o.type == "MESH"
                  and o.name.startswith(("AlphaShard_", "DecoyShard_"))), key=lambda o: o.name)
if not objects:
    raise RuntimeError("No generated shards found")

for obj in objects:
    mesh = obj.data
    mesh.calc_loop_triangles()
    uv = mesh.uv_layers.get("ImageUV")
    decoy = mesh.uv_layers.get("DecoyUV")
    if decoy is None:
        raise RuntimeError(f"Missing DecoyUV on {obj.name}")
    matrix = obj.matrix_world
    phase = int(hashlib.sha256(obj.name.encode()).hexdigest()[:8], 16) / 0xffffffff
    tier = obj.color[0]
    lookup = {}
    for tri in mesh.loop_triangles:
        group = 2 if obj.name.startswith("DecoyShard_") else (0 if tri.material_index == 0 else 1)
        for loop in tri.loops:
            vi = mesh.loops[loop].vertex_index
            a = tuple(uv.data[loop].uv) if uv else (0, 0)
            b = tuple(decoy.data[loop].uv)
            key = (vi, a, b)
            if key not in lookup:
                p = matrix @ mesh.vertices[vi].co
                lookup[key] = len(vertices)
                vertices.append((*p, *a, *b, phase, tier))
            indices[group].append(lookup[key])

with (out / "SunflowerShards.bytes").open("wb") as f:
    f.write(struct.pack("<4I", len(vertices), *(len(v) for v in indices)))
    for v in vertices:
        f.write(struct.pack("<9f", *v))
    for group in indices:
        f.write(struct.pack(f"<{len(group)}I", *group))

front = next(o for o in objects if o.name.startswith("AlphaShard_"))
image = next(n.image for n in front.data.materials[0].node_tree.nodes
             if n.type == "TEX_IMAGE" and n.image and n.image.packed_file)
(out / "Sunflower.png").write_bytes(image.packed_file.data)
print(f"Exported {len(objects)} shards, {len(vertices)} vertices, texture {image.name}")

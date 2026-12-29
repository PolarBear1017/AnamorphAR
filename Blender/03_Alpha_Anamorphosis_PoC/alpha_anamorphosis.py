"""Perspective anamorphosis for an arbitrary transparent PNG. Run in Blender."""
import math
import random
from array import array
from pathlib import Path

import bpy
from mathutils import Vector

# Set an absolute path here to use your own transparent PNG.
def find_project_dir():
    candidates = []
    if globals().get("__file__"):
        candidates.append(Path(__file__).resolve().parent)
    if bpy.data.filepath:
        candidates.append(Path(bpy.data.filepath).resolve().parent)
    candidates.append(Path(r"C:\AnamorphAR\Blender\03_Alpha_Anamorphosis_PoC"))
    for folder in candidates:
        if (folder / "resource" / "sunflower.png").is_file():
            return folder
    raise FileNotFoundError("找不到 resource/sunflower.png，請確認 03 專案資料夾位置。")


SCRIPT_DIR = find_project_dir()
IMAGE_PATH = SCRIPT_DIR / "resource" / "sunflower.png"
OUTPUT_PATH = SCRIPT_DIR / "alpha_anamorphosis.blend"
SHARD_COUNT = 240
IMAGE_WIDTH = 8.0
MASK_GRID = 256
ALPHA_THRESHOLD = 0.12
CAMERA_DISTANCE = 18.0
CLOUD_CENTER_Z = -5.0
DEPTH_SCATTER = 8.0
GAP = 0.006
THICKNESS = (0.08, 0.30)
DECOY_TEXTURE = True
REVEAL_ANGLE = (4.0, 24.0)  # degrees from the solution ray
DISTRACTOR_COUNT = 160
FRONT_TILT = 0.65  # maximum depth slope before perspective compensation
STAGGER_REVEAL = True
VIEW_FADING = True
FADE_FREQUENCY = 13.0
FADE_LOW = -0.55  # raise this to hide more shards at off-solution angles
FADE_HIGH = 0.05
SEED = 10


def clip_halfplane(poly, value):
    """Keep points with value <= 0, interpolating crossings."""
    if not poly:
        return []
    result = []
    a = poly[-1]
    va = value(a)
    for b in poly:
        vb = value(b)
        if (va <= 0) != (vb <= 0):
            t = va / (va - vb)
            result.append((a[0] + t * (b[0] - a[0]), a[1] + t * (b[1] - a[1])))
        if vb <= 0:
            result.append(b)
        a, va = b, vb
    return result


def clip_triangle(poly, tri):
    for a, b in zip(tri, tri[1:] + tri[:1]):
        poly = clip_halfplane(poly, lambda p, a=a, b=b:
            (b[1]-a[1])*(p[0]-a[0]) - (b[0]-a[0])*(p[1]-a[1]))
    return poly


def read_mask(image, width, height):
    iw, ih = image.size
    pixels = array("f", [0]) * len(image.pixels)
    image.pixels.foreach_get(pixels)
    channels = len(pixels) // (iw * ih)
    def alpha(u, v):
        x = max(0, min(iw-1, u*(iw-1)))
        y = max(0, min(ih-1, v*(ih-1)))
        x0, y0 = int(x), int(y)
        x1, y1 = min(iw-1, x0+1), min(ih-1, y0+1)
        tx, ty = x-x0, y-y0
        def at(i, j):
            return pixels[(j*iw+i)*channels+3] if channels >= 4 else 1.0
        return ((1-tx)*at(x0,y0)+tx*at(x1,y0))*(1-ty) + ((1-tx)*at(x0,y1)+tx*at(x1,y1))*ty
    nx = MASK_GRID
    ny = max(8, round(nx*height/width))
    xs = [(i/nx-.5)*width for i in range(nx+1)]
    ys = [(j/ny-.5)*height for j in range(ny+1)]
    mask = [[alpha(i/nx, j/ny) for i in range(nx+1)] for j in range(ny+1)]
    return xs, ys, mask, alpha


def make_seeds(width, height, alpha, rng):
    seeds = []
    for _ in range(SHARD_COUNT * 1000):
        u, v = rng.random(), rng.random()
        if alpha(u, v) > ALPHA_THRESHOLD:
            seeds.append(((u-.5)*width, (v-.5)*height))
            if len(seeds) == SHARD_COUNT:
                return seeds
    raise ValueError("Image has too little opaque area for the requested seeds")


def voronoi_cell(seed, seeds, width, height):
    poly = [(-width/2,-height/2), (width/2,-height/2),
            (width/2,height/2), (-width/2,height/2)]
    sx, sy = seed
    for tx, ty in seeds:
        if (tx, ty) == seed:
            continue
        nx, ny = tx-sx, ty-sy
        limit = (tx*tx+ty*ty-sx*sx-sy*sy)/2
        poly = clip_halfplane(poly, lambda p: p[0]*nx+p[1]*ny-limit)
        if not poly:
            break
    return poly


def masked_mesh(poly, xs, ys, mask):
    """Intersect the Voronoi cell with the piecewise-linear alpha contour."""
    from bisect import bisect_left, bisect_right
    vertices, faces, lookup = [], [], {}
    def index(p):
        key = (round(p[0], 7), round(p[1], 7))
        if key not in lookup:
            lookup[key] = len(vertices)
            vertices.append(key)
        return lookup[key]
    ix0 = max(0, bisect_right(xs, min(p[0] for p in poly))-1)
    ix1 = min(len(xs)-1, bisect_left(xs, max(p[0] for p in poly))+1)
    iy0 = max(0, bisect_right(ys, min(p[1] for p in poly))-1)
    iy1 = min(len(ys)-1, bisect_left(ys, max(p[1] for p in poly))+1)
    for j in range(iy0, iy1):
        for i in range(ix0, ix1):
            corners = [(xs[i],ys[j]), (xs[i+1],ys[j]),
                       (xs[i+1],ys[j+1]), (xs[i],ys[j+1])]
            alphas = [mask[j][i],mask[j][i+1],mask[j+1][i+1],mask[j+1][i]]
            for ids in ((0,1,2),(0,2,3)):
                if max(alphas[k] for k in ids) <= ALPHA_THRESHOLD:
                    continue
                tri = [corners[k] for k in ids]
                part = clip_triangle(poly, tri)
                if len(part) < 3:
                    continue
                # Linear alpha interpolation over this grid triangle.
                a, b, c = tri
                av, bv, cv = [alphas[k] for k in ids]
                det = (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
                def below(p):
                    u = ((p[0]-a[0])*(c[1]-a[1])-(p[1]-a[1])*(c[0]-a[0]))/det
                    v = ((b[0]-a[0])*(p[1]-a[1])-(b[1]-a[1])*(p[0]-a[0]))/det
                    return ALPHA_THRESHOLD - (av+u*(bv-av)+v*(cv-av))
                part = clip_halfplane(part, below)
                ids_out = list(dict.fromkeys(index(p) for p in part))
                if len(ids_out) >= 3:
                    faces.append(tuple(ids_out))
    return vertices, faces


def project(x, y, z):
    scale = (CAMERA_DISTANCE-z)/CAMERA_DISTANCE
    return (x*scale, y*scale, z)


def alignment_factor(nodes, links, stagger=False):
    """One at the solution ray, zero beyond the reveal angle."""
    def node(kind):
        return nodes.new(kind)
    geom = node("ShaderNodeNewGeometry")
    incoming = node("ShaderNodeVectorTransform")
    incoming.vector_type = "VECTOR"
    incoming.convert_from, incoming.convert_to = "WORLD", "OBJECT"
    links.new(geom.outputs["Incoming"], incoming.inputs["Vector"])
    coords = node("ShaderNodeTexCoord")
    ray = node("ShaderNodeVectorMath")
    ray.operation = "SUBTRACT"
    ray.inputs[0].default_value = (0,0,CAMERA_DISTANCE)
    links.new(coords.outputs["Object"], ray.inputs[1])
    norm = node("ShaderNodeVectorMath")
    norm.operation = "NORMALIZE"
    links.new(ray.outputs["Vector"], norm.inputs[0])
    inc_norm = node("ShaderNodeVectorMath")
    inc_norm.operation = "NORMALIZE"
    links.new(incoming.outputs["Vector"], inc_norm.inputs[0])
    dot = node("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    links.new(norm.outputs["Vector"], dot.inputs[0])
    links.new(inc_norm.outputs["Vector"], dot.inputs[1])
    ramp = node("ShaderNodeMapRange")
    ramp.interpolation_type = "SMOOTHERSTEP"
    ramp.inputs["From Min"].default_value = math.cos(math.radians(REVEAL_ANGLE[1]))
    ramp.inputs["From Max"].default_value = math.cos(math.radians(REVEAL_ANGLE[0]))
    if stagger:
        info = node("ShaderNodeObjectInfo")
        separate = node("ShaderNodeSeparateColor")
        links.new(info.outputs["Color"], separate.inputs["Color"])
        for socket, start, end in (("From Min", 13, 32), ("From Max", 2, 9)):
            remap = node("ShaderNodeMath")
            remap.operation = "MULTIPLY_ADD"
            a, b = math.cos(math.radians(start)), math.cos(math.radians(end))
            links.new(separate.outputs["Red"], remap.inputs[0])
            remap.inputs[1].default_value = b-a
            remap.inputs[2].default_value = a
            links.new(remap.outputs[0], ramp.inputs[socket])
    links.new(dot.outputs["Value"], ramp.inputs["Value"])
    return ramp.outputs["Result"]


def view_visibility(nodes, links, preserve_solution):
    """Smooth, per-object visibility changes across viewing directions."""
    def node(kind):
        return nodes.new(kind)
    geom = node("ShaderNodeNewGeometry")
    local = node("ShaderNodeVectorTransform")
    local.vector_type = "VECTOR"
    local.convert_from, local.convert_to = "WORLD", "OBJECT"
    links.new(geom.outputs["Incoming"], local.inputs["Vector"])
    unit = node("ShaderNodeVectorMath")
    unit.operation = "NORMALIZE"
    links.new(local.outputs["Vector"], unit.inputs[0])
    dot = node("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    links.new(unit.outputs["Vector"], dot.inputs[0])
    dot.inputs[1].default_value = Vector((.73,.41,.55)).normalized()
    info = node("ShaderNodeObjectInfo")
    phase = node("ShaderNodeMath")
    phase.operation = "MULTIPLY"
    links.new(info.outputs["Random"], phase.inputs[0])
    phase.inputs[1].default_value = math.tau
    wave = node("ShaderNodeMath")
    wave.operation = "MULTIPLY_ADD"
    links.new(dot.outputs["Value"], wave.inputs[0])
    wave.inputs[1].default_value = FADE_FREQUENCY
    links.new(phase.outputs[0], wave.inputs[2])
    sine = node("ShaderNodeMath")
    sine.operation = "SINE"
    links.new(wave.outputs[0], sine.inputs[0])
    ramp = node("ShaderNodeMapRange")
    ramp.interpolation_type = "SMOOTHERSTEP"
    ramp.inputs["From Min"].default_value = FADE_LOW
    ramp.inputs["From Max"].default_value = FADE_HIGH
    links.new(sine.outputs[0], ramp.inputs["Value"])
    visibility = ramp.outputs["Result"]
    if preserve_solution:
        keep = node("ShaderNodeMath")
        keep.operation = "MAXIMUM"
        links.new(visibility, keep.inputs[0])
        links.new(alignment_factor(nodes, links), keep.inputs[1])
        visibility = keep.outputs[0]
    return visibility


def apply_view_fade(nodes, links, surface, preserve_solution):
    if not VIEW_FADING:
        return surface
    transparent = nodes.new("ShaderNodeBsdfTransparent")
    mix = nodes.new("ShaderNodeMixShader")
    links.new(view_visibility(nodes, links, preserve_solution), mix.inputs[0])
    links.new(transparent.outputs[0], mix.inputs[1])
    links.new(surface, mix.inputs[2])
    return mix.outputs[0]


def make_material(image):
    mat = bpy.data.materials.new("Image with angle-dependent texture")
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    def node(kind):
        return nodes.new(kind)
    def texture(uv_name):
        uv = node("ShaderNodeUVMap")
        uv.uv_map = uv_name
        tex = node("ShaderNodeTexImage")
        tex.image = image
        links.new(uv.outputs["UV"], tex.inputs["Vector"])
        return tex
    original = texture("ImageUV")
    color = original.outputs["Color"]
    if DECOY_TEXTURE:
        decoy = texture("DecoyUV")
        mix = node("ShaderNodeMixRGB")
        links.new(alignment_factor(nodes, links, stagger=STAGGER_REVEAL), mix.inputs[0])
        links.new(decoy.outputs["Color"], mix.inputs[1])
        links.new(color, mix.inputs[2])
        color = mix.outputs["Color"]
    emission = node("ShaderNodeEmission")
    links.new(color, emission.inputs["Color"])
    out = node("ShaderNodeOutputMaterial")
    links.new(apply_view_fade(nodes, links, emission.outputs[0], True), out.inputs["Surface"])
    return mat


def make_pattern_material(image, fade_at_solution=False):
    mat = bpy.data.materials.new("Distractor patterns" if fade_at_solution else "Patterns on shard backs and sides")
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.clear()
    uv = nodes.new("ShaderNodeUVMap")
    uv.uv_map = "DecoyUV"
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = image
    links.new(uv.outputs["UV"], tex.inputs["Vector"])
    shader = nodes.new("ShaderNodeBsdfPrincipled")
    shader.inputs["Roughness"].default_value = .9
    shader.inputs["Emission Strength"].default_value = .55
    links.new(tex.outputs["Color"], shader.inputs["Base Color"])
    links.new(tex.outputs["Color"], shader.inputs["Emission Color"])
    surface = shader.outputs["BSDF"]
    if fade_at_solution:
        transparent = nodes.new("ShaderNodeBsdfTransparent")
        mix = nodes.new("ShaderNodeMixShader")
        links.new(alignment_factor(nodes, links), mix.inputs[0])
        links.new(surface, mix.inputs[1])
        links.new(transparent.outputs[0], mix.inputs[2])
        surface = mix.outputs[0]
    surface = apply_view_fade(nodes, links, surface, not fade_at_solution)
    out = nodes.new("ShaderNodeOutputMaterial")
    links.new(surface, out.inputs["Surface"])
    return mat


def pattern_mapping(mesh, centers, rng):
    """Use consistent planar projections across the small faces of each shard."""
    coords = [v.co.copy() for v in mesh.vertices]
    origin = sum(coords, Vector((0,0,0))) / len(coords)
    radius = max((p-origin).length for p in coords) or 1
    u,v = rng.choice(centers)
    angle = rng.uniform(0, math.tau)
    ca,sa = math.cos(angle), math.sin(angle)
    scale = rng.uniform(.018,.035)/radius
    def mapping(face, vertex):
        p = coords[vertex] - origin
        normal = face.normal
        axis = max(range(3), key=lambda k: abs(normal[k]))
        x,y = ((p.y,p.z) if axis == 0 else (p.x,p.z) if axis == 1 else (p.x,p.y))
        return (u+scale*(x*ca-y*sa), v+scale*(x*sa+y*ca))
    return mapping


def add_distractors(collection, root, material, centers, width, height, rng):
    """Add irregular, textured fragments that fade away at the solution view."""
    for i in range(DISTRACTOR_COUNT):
        x = rng.uniform(-.65,.65)*width
        y = rng.uniform(-.65,.65)*height
        z = CLOUD_CENTER_Z + rng.uniform(-DEPTH_SCATTER, DEPTH_SCATTER)
        radius = rng.uniform(.035,.095)*min(width,height)
        sides = rng.randint(4,7)
        angles = sorted(rng.uniform(0, math.tau) for _ in range(sides))
        outline = [(x+radius*rng.uniform(.65,1.2)*math.cos(a),
                    y+radius*rng.uniform(.65,1.2)*math.sin(a)) for a in angles]
        tx,ty = rng.uniform(-FRONT_TILT,FRONT_TILT), rng.uniform(-FRONT_TILT,FRONT_TILT)
        front = [project(px,py,z+tx*(px-x)+ty*(py-y)) for px,py in outline]
        back_z = z-rng.uniform(*THICKNESS)*rng.uniform(1,2)
        inset = rng.uniform(.55,.95)
        back = [project(x+(px-x)*inset,y+(py-y)*inset,back_z) for px,py in outline]
        faces = [tuple(range(sides)), tuple(reversed(range(sides,2*sides)))]
        faces += [(j,sides+j,sides+(j+1)%sides,(j+1)%sides) for j in range(sides)]
        mesh = bpy.data.meshes.new(f"DecoyMesh_{i:04}")
        mesh.from_pydata(front+back, [], faces)
        mesh.materials.append(material)
        mesh.update()
        uv = mesh.uv_layers.new(name="DecoyUV")
        mapping = pattern_mapping(mesh, centers, rng)
        for face in mesh.polygons:
            for loop in face.loop_indices:
                uv.data[loop].uv = mapping(face, mesh.loops[loop].vertex_index)
        obj = bpy.data.objects.new(f"DecoyShard_{i:04}", mesh)
        collection.objects.link(obj)
        obj.parent = root


def build():
    if not 0 < GAP < 1 or CLOUD_CENTER_Z+DEPTH_SCATTER >= CAMERA_DISTANCE-1:
        raise ValueError("Invalid gap or camera/depth settings")
    image = bpy.data.images.load(str(IMAGE_PATH), check_existing=False)
    image.pack()
    iw, ih = image.size
    width, height = IMAGE_WIDTH, IMAGE_WIDTH*ih/iw
    xs, ys, mask, alpha = read_mask(image, width, height)
    rng = random.Random(SEED)
    seeds = make_seeds(width, height, alpha, rng)
    scene = bpy.context.scene
    # Replace only this generator's collection on subsequent runs.
    name = "AlphaAnamorphosis"
    old = bpy.data.collections.get(name)
    if old:
        for obj in list(old.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
        bpy.data.collections.remove(old)
    for obj in list(scene.objects):
        obj.hide_render = True
        obj.hide_set(True)
    collection = bpy.data.collections.new(name)
    scene.collection.children.link(collection)
    root = bpy.data.objects.new("Illusion_Rotate_This", None)
    collection.objects.link(root)
    front_mat = make_material(image)
    side_mat = make_pattern_material(image)
    distractor_mat = make_pattern_material(image, fade_at_solution=True)
    opaque = [(x/32, y/32) for y in range(1,32) for x in range(1,32)
              if alpha(x/32,y/32) > .98]
    if not opaque:
        opaque = [(x/128, y/128) for y in range(1,128) for x in range(1,128)
                  if alpha(x/128,y/128) > ALPHA_THRESHOLD]
    safe = [(u,v) for u,v in opaque if all(
        alpha(u+.04*math.cos(a*math.tau/8), v+.04*math.sin(a*math.tau/8)) > .9
        for a in range(8))]
    centers = safe or opaque
    count = 0
    for i, seed in enumerate(seeds):
        poly = voronoi_cell(seed, seeds, width, height)
        if len(poly) < 3:
            continue
        points, faces = masked_mesh(poly, xs, ys, mask)
        if not faces:
            continue
        cx = sum(p[0] for p in poly)/len(poly)
        cy = sum(p[1] for p in poly)/len(poly)
        points = [(cx+(x-cx)*(1-GAP), cy+(y-cy)*(1-GAP)) for x,y in points]
        z = CLOUD_CENTER_Z + rng.uniform(-DEPTH_SCATTER, DEPTH_SCATTER)
        thickness = rng.uniform(*THICKNESS)
        tx,ty = rng.uniform(-FRONT_TILT,FRONT_TILT), rng.uniform(-FRONT_TILT,FRONT_TILT)
        front = [project(x,y,z+tx*(x-cx)+ty*(y-cy)) for x,y in points]
        # Preserve the mask in projection, including holes and concave edges.
        back = [project(x,y,z+tx*(x-cx)+ty*(y-cy)-thickness) for x,y in points]
        n = len(front)
        all_faces = list(faces) + [tuple(n+k for k in reversed(f)) for f in faces]
        edges = {}
        for f in faces:
            for a,b in zip(f, f[1:]+f[:1]):
                key = tuple(sorted((a,b)))
                if key in edges:
                    edges[key][0] += 1
                else:
                    edges[key] = [1,a,b]
        all_faces += [(a,n+a,n+b,b) for uses,a,b in edges.values() if uses == 1]
        mesh = bpy.data.meshes.new(f"AlphaShardMesh_{i:04}")
        mesh.from_pydata(front+back, [], all_faces)
        mesh.materials.append(front_mat)
        mesh.materials.append(side_mat)
        mesh.update()
        uv = mesh.uv_layers.new(name="ImageUV")
        decoy_uv = mesh.uv_layers.new(name="DecoyUV")
        mesh.uv_layers.active = uv
        du,dv = rng.choice(centers)
        angle = rng.uniform(0,math.tau)
        ca,sa = math.cos(angle),math.sin(angle)
        extent = max(math.hypot(x-cx,y-cy) for x,y in points) or 1
        mapping = pattern_mapping(mesh, centers, rng)
        for face in mesh.polygons:
            face.material_index = 0 if face.index < len(faces) else 1
            for loop in face.loop_indices:
                k = mesh.loops[loop].vertex_index % n
                x,y = points[k]
                uv.data[loop].uv = (.5+x/width, .5+y/height)
                dx,dy = (x-cx)/extent, (y-cy)/extent
                if face.index < len(faces):
                    decoy_uv.data[loop].uv = (du+.035*(dx*ca-dy*sa), dv+.035*(dx*sa+dy*ca))
                else:
                    decoy_uv.data[loop].uv = mapping(face, mesh.loops[loop].vertex_index)
        obj = bpy.data.objects.new(f"AlphaShard_{i:04}", mesh)
        collection.objects.link(obj)
        obj.parent = root
        tier = rng.random()
        obj.color = (tier, tier, tier, 1)
        count += 1
    add_distractors(collection, root, distractor_mat, centers, width, height, rng)
    cam_data = bpy.data.cameras.new("AlignmentCamera")
    cam = bpy.data.objects.new("AlignmentCamera", cam_data)
    collection.objects.link(cam)
    scene.camera = cam
    cam_data.lens, cam_data.sensor_width = 45, 36
    cam_data.clip_end = 200
    orbit_center = Vector((0,0,CLOUD_CENTER_Z))
    distance = CAMERA_DISTANCE-CLOUD_CENTER_Z
    for frame, degrees in ((1,0),(45,48),(90,-52),(130,28),(160,0)):
        a = math.radians(degrees)
        cam.location = (distance*math.sin(a), 0, CLOUD_CENTER_Z+distance*math.cos(a))
        cam.rotation_euler = (0,a,0)
        cam.keyframe_insert(data_path="location", frame=frame)
        cam.keyframe_insert(data_path="rotation_euler", frame=frame)
    light_data = bpy.data.lights.new("Fragment_Area", "AREA")
    light_data.energy, light_data.size = 1800, 10
    light = bpy.data.objects.new("Fragment_Area", light_data)
    collection.objects.link(light)
    light.location = (3,5,12)
    light.rotation_euler = (orbit_center-light.location).to_track_quat("-Z","Y").to_euler()
    scene.frame_start, scene.frame_end = 1,160
    scene.frame_set(1)
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 24
    scene.cycles.transparent_max_bounces = 64
    scene.render.resolution_x = 1000
    scene.render.resolution_y = max(1, round(1000*height/width))
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = "Standard"
    bpy.ops.object.select_all(action="DESELECT")
    root.select_set(True)
    bpy.context.view_layer.objects.active = root
    for area in (bpy.context.screen.areas if bpy.context.screen else []):
        if area.type == "VIEW_3D":
            area.spaces.active.region_3d.view_perspective = "CAMERA"
            area.spaces.active.shading.type = "MATERIAL"
    print(f"Created {count} alpha-contour shards and {DISTRACTOR_COUNT} distractors")


if __name__ == "__main__":
    build()
    bpy.ops.wm.save_as_mainfile(filepath=str(OUTPUT_PATH))

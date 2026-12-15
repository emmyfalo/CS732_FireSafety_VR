# Mabkhara (incense burner) for the CS732 VR Fire Safety Training.
# Open Blender -> Scripting tab -> New -> paste this file -> Run Script (Alt+P).
# It draws half of the side outline, spins it around the Z axis (4 steps = the traditional square mabkhara),
# gives it Wood / DarkWood / Gold materials, softens the edges with a Bevel modifier and exports
# Assets/Resources/Models/Mabkhara.fbx (Unity picks it up automatically).
import os
import math
import bpy
import bmesh

# Change this if your project is somewhere else.
EXPORT = os.path.expanduser("~/UnityProjects/CS732_FireSafety_VR/Assets/Resources/Models/Mabkhara.fbx")
STEPS = 4   # 4 = square (traditional), 32 = round

# Half of the side outline: (distance from the centre, height). Units are arbitrary: Unity scales it to 15 cm.
PROFILE = [
    (0.00, 0.00),  # centre of the bottom
    (0.55, 0.00),  # foot edge
    (0.55, 0.20),  # foot top
    (0.38, 0.25),  # step in
    (0.38, 0.65),  # lower body
    (0.22, 0.75),  # waist
    (0.22, 0.95),  # waist top
    (0.45, 1.05),  # flare out
    (0.60, 1.30),  # bowl outside
    (0.60, 1.40),  # rim top
    (0.50, 1.40),  # rim inside
    (0.45, 1.25),  # bowl floor edge
    (0.00, 1.25),  # centre of the bowl
]

# ---- start from an empty scene ----
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete()

# ---- 1. the outline as connected points ----
mesh = bpy.data.meshes.new("Mabkhara")
obj = bpy.data.objects.new("Mabkhara", mesh)
bpy.context.collection.objects.link(obj)
bm = bmesh.new()
verts = [bm.verts.new((x, 0.0, z)) for x, z in PROFILE]
edges = [bm.edges.new((verts[i], verts[i + 1])) for i in range(len(verts) - 1)]

# ---- 2. Spin 360 degrees around Z ----
bmesh.ops.spin(bm, geom=verts + edges, cent=(0, 0, 0), axis=(0, 0, 1),
               angle=math.radians(360), steps=STEPS, use_duplicate=False)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0001)   # close the seam and the centre points
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(mesh)
bm.free()
obj.rotation_euler[2] = math.radians(45)   # flat sides facing front, like a real one

# ---- 3. materials (Unity maps these names to its own colours) ----
def material(name, rgb, metal=0.0, rough=0.6):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
        bsdf.inputs["Metallic"].default_value = metal
        bsdf.inputs["Roughness"].default_value = rough
    m.diffuse_color = (*rgb, 1.0)
    return m

wood = material("Wood", (0.30, 0.16, 0.09))
dark = material("DarkWood", (0.16, 0.08, 0.045))
gold = material("Gold", (0.83, 0.62, 0.22), metal=0.9, rough=0.3)
for m in (wood, dark, gold):
    obj.data.materials.append(m)

for poly in obj.data.polygons:
    z = poly.center.z
    if 0.17 <= z <= 0.24 or z >= 1.30:      # band on top of the foot, and the rim
        poly.material_index = 2              # Gold
    elif 0.66 <= z <= 0.99:                  # the narrow waist
        poly.material_index = 1              # DarkWood
    else:
        poly.material_index = 0              # Wood

# ---- 4. softer edges ----
bev = obj.modifiers.new("Bevel", "BEVEL")
bev.width = 0.015
bev.segments = 2
bev.limit_method = "ANGLE"
for poly in obj.data.polygons:
    poly.use_smooth = False   # keep the flat carved faces crisp

# ---- 5. export for Unity ----
bpy.context.view_layer.objects.active = obj
obj.select_set(True)
os.makedirs(os.path.dirname(EXPORT), exist_ok=True)
bpy.ops.export_scene.fbx(filepath=EXPORT, use_selection=True, object_types={"MESH"},
                         apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True,
                         use_mesh_modifiers=True, axis_forward="-Z", axis_up="Y")
print("Exported", EXPORT)

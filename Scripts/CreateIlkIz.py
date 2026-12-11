"""Build the original graybox level with Unreal Editor's asset APIs."""
import unreal as ue

PATH = "/Game/Maps/IlkIz"
levels = ue.get_editor_subsystem(ue.LevelEditorSubsystem)
actors = ue.get_editor_subsystem(ue.EditorActorSubsystem)
mission_point = ue.load_class(None, "/Script/MIT.MitPoint")
if mission_point is None:
    raise RuntimeError("Build MITEditor before generating IlkIz")
if ue.EditorAssetLibrary.does_asset_exist(PATH):
    raise RuntimeError("IlkIz already exists; preserve authored changes")
ue.EditorAssetLibrary.make_directory("/Game/Maps")
if not levels.new_level(PATH):
    raise RuntimeError("Cannot create IlkIz")

cube = ue.load_asset("/Engine/BasicShapes/Cube.Cube")
sphere = ue.load_asset("/Engine/BasicShapes/Sphere.Sphere")
cylinder = ue.load_asset("/Engine/BasicShapes/Cylinder.Cylinder")

def spawn(cls, name, x, y, z, rotation=None):
    actor = actors.spawn_actor_from_class(cls, ue.Vector(x, y, z), rotation or ue.Rotator())
    if actor is None:
        raise RuntimeError("Cannot spawn " + name)
    actor.set_actor_label(name)
    return actor

def shape(name, pos, size, mesh=cube):
    actor = spawn(ue.StaticMeshActor, name, *pos)
    actor.static_mesh_component.set_static_mesh(mesh)
    actor.set_actor_scale3d(ue.Vector(*(value / 100 for value in size)))
    return actor

def sign(name, text, pos, yaw=180, size=52):
    actor = spawn(ue.TextRenderActor, name, *pos, ue.Rotator(yaw=yaw))
    component = actor.get_component_by_class(ue.TextRenderComponent)
    component.set_text(text)
    component.set_world_size(size)
    component.set_text_render_color(ue.Color(229, 164, 99, 255))

def point(step, name, x, y):
    actor = spawn(mission_point, name, x, y, 105)
    actor.set_editor_property("step", step)

def facade(name, x, y, width):
    for offset in (-1, 1):
        shape(name + " yan duvar", (x, y + width * offset / 2, 170), (620, 35, 340))
        shape(name + " giriş cephesi", (x - 310, y + width * offset * 0.31, 150), (35, width * 0.36, 300))
    shape(name + " arka duvar", (x + 310, y, 170), (35, width, 340))
    shape(name + " çatı", (x, y, 340), (650, width + 40, 40))
    sign(name, name, (x - 333, y + width * 0.35, 292))

def witness(name, x, y):
    shape(name + " gövde", (x, y, 77), (46, 38, 95), cylinder)
    shape(name + " baş", (x, y, 145), (36, 34, 46), sphere)
    sign(name, name, (x - 30, y + 65, 224), size=30)

shape("Rıhtım zemini", (1750, 0, -60), (4400, 2400, 120))
shape("Cadde", (1750, 0, 1), (4220, 440, 2))
for x in range(100, 3850, 300):
    shape("Yol çizgisi", (x, 0, 3), (110, 8, 1))
for x in range(100, 3600, 440):
    shape("Kıyı korkuluğu", (x, -1090, 50), (410, 25, 100))
    shape("Sahil aydınlatması", (x, -700, 146), (18, 18, 292), cylinder)
shape("Su düzlemi", (1750, -2620, -120), (6500, 2800, 25))
spawn(ue.PlayerStart, "Mert Karahan", 0, 410, 110)
spawn(ue.DirectionalLight, "Gün ışığı", 0, 0, 1100, ue.Rotator(pitch=-44, yaw=-34))
spawn(ue.SkyLight, "Gökyüzü ışığı", 0, 0, 800)
spawn(ue.SkyAtmosphere, "Gökyüzü", 0, 0, 0)
spawn(ue.ExponentialHeightFog, "Kıyı sisi", 0, 0, 0)

witness("Elif Arslan", 390, 410)
point(0, "Brifing", 310, 410)
facade("Anadolu Sofrası", 1180, 410, 710)
witness("Lokanta çalışanı", 1270, 545)
point(1, "Tanık ifadesi", 1195, 545)
sign("Lokanta menüsü", "Mercimek çorbası  /  Pilav  /  Çay", (1470, 630, 218), size=30)
shape("Masa", (1280, 260, 40), (115, 75, 80))
shape("Vapur bileti", (1260, 260, 82), (19, 9, 3))
point(2, "Vapur bileti", 1180, 260)
witness("Elif Arslan", 1680, 410)
point(3, "Bulguyu bildir", 1600, 410)
facade("Rıhtım Bürosu", 3040, 410, 780)
point(5, "Rıhtım bürosu", 2650, 410)
shape("Delil panosu", (3295, 410, 150), (22, 205, 130))
sign("Delil başlığı", "20.38 kayıt / 21.00 ifade", (3278, 510, 192), size=22)
point(6, "Delil karşılaştırması", 3170, 410)

for x, name in [(560, "Usta Döner"), (1750, "Boğaz Çay Evi"), (2540, "Mahalle Fırını")]:
    shape(name, (x, 990, 270), (400, 300, 540))
    sign(name, name, (x - 202, 1100, 215), size=32)

if not levels.save_current_level():
    raise RuntimeError("Cannot save IlkIz")
ue.log("MIT_MAP_SAVED " + PATH)

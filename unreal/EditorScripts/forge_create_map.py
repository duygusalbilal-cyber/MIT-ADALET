# Unreal Game Forge — harita oluşturma betiği.
# Unreal'ın kendi Level Editor alt sistemiyle gerçek bir .umap oluşturur, kaydeder ve yeniden yükleyerek doğrular.
# Üretilen haritalar gri kutu (blockout) taslaklarıdır: gerçek şehir/arazi modeli içermez.
import json
import os
import random
import traceback

import unreal


def _write_result(data):
    path = os.environ.get("FORGE_RESULT")
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
    os.replace(tmp, path)


def _load_job():
    with open(os.environ["FORGE_JOB"], encoding="utf-8") as f:
        return json.load(f)


ACTORS = unreal.get_editor_subsystem(unreal.EditorActorSubsystem)
LEVELS = unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
CUBE = None


def _cube():
    global CUBE
    if CUBE is None:
        CUBE = unreal.load_asset("/Engine/BasicShapes/Cube.Cube")
        if CUBE is None:
            raise RuntimeError("/Engine/BasicShapes/Cube bulunamadı")
    return CUBE


def spawn(cls, loc=(0, 0, 0), rot=(0, 0, 0), label=None):
    actor = ACTORS.spawn_actor_from_class(cls, unreal.Vector(*loc), unreal.Rotator(*rot))
    if actor is None:
        raise RuntimeError("Aktör oluşturulamadı: " + str(cls))
    if label:
        actor.set_actor_label(label)
    return actor


def block(loc, size, rot=(0, 0, 0), label="Block"):
    """size: santimetre cinsinden (x, y, z). Temel küp 100 cm."""
    a = spawn(unreal.StaticMeshActor, loc, rot, label)
    comp = a.get_editor_property("static_mesh_component")
    comp.set_static_mesh(_cube())
    a.set_actor_scale3d(unreal.Vector(size[0] / 100.0, size[1] / 100.0, size[2] / 100.0))
    return a


def lighting():
    sun = spawn(unreal.DirectionalLight, (0, 0, 1000), (0, -45, 30), "Sun")
    try:
        sun.get_editor_property("directional_light_component").set_editor_property("atmosphere_sun_light", True)
    except Exception:  # noqa: BLE001 — eski sürümlerde özellik adı farklı olabilir
        pass
    spawn(unreal.SkyAtmosphere, (0, 0, 0), label="SkyAtmosphere")
    sky = spawn(unreal.SkyLight, (0, 0, 500), label="SkyLight")
    try:
        sky.get_editor_property("light_component").set_editor_property("real_time_capture", True)
    except Exception:  # noqa: BLE001
        pass
    spawn(unreal.ExponentialHeightFog, (0, 0, 0), label="Fog")


def floor(size_m):
    block((0, 0, -50), (size_m * 100, size_m * 100, 100), label="Floor")


def navmesh(size_m, height=2000):
    vol = spawn(unreal.NavMeshBoundsVolume, (0, 0, 0), label="NavMeshBounds")
    # Varsayılan fırça 200 birimlik küptür.
    vol.set_actor_scale3d(unreal.Vector(size_m * 100 / 200.0, size_m * 100 / 200.0, height / 200.0))


def player_start(loc=(0, 0, 120)):
    spawn(unreal.PlayerStart, loc, label="PlayerStart")


def load_project_class(project, name):
    cls = unreal.load_class(None, "/Script/{}.{}".format(project, name))
    if cls is None:
        unreal.log_warning("[Forge] Sınıf yüklenemedi (C++ derlendi mi?): " + name)
    return cls


def samples(job, origin=(0, 0)):
    spawned = []
    project = job["project"]
    if job.get("spawn_npc"):
        npc = load_project_class(project, "ForgeNPCCharacter")
        if npc:
            for i in range(3):
                spawn(npc, (origin[0] + 600 + i * 300, origin[1] - 400 + i * 250, 120), label="NPC_{}".format(i + 1))
                spawned.append("NPC_{}".format(i + 1))
    if job.get("spawn_pickups"):
        pickup = load_project_class(project, "ForgePickupActor")
        if pickup:
            for i in range(3):
                a = spawn(pickup, (origin[0] - 500 + i * 250, origin[1] + 500, 40), label="Clue_{}".format(i + 1))
                a.set_editor_property("item_id", "Clue{}".format(i + 1))
                if job.get("layout") == "quest-test":
                    a.set_editor_property("quest_id", "FindClues")
                spawned.append("Clue_{}".format(i + 1))
    return spawned


def build_layout(job):
    layout = job["layout"]
    spawned = []
    if layout == "empty":
        floor(40)
    elif layout in ("test-arena", "quest-test"):
        floor(100)
        random.seed(7)
        for i in range(10):
            x, y = random.randint(-3500, 3500), random.randint(-3500, 3500)
            if abs(x) < 800 and abs(y) < 800:
                continue
            block((x, y, 100), (random.choice([200, 400]), random.choice([200, 400]), random.choice([200, 300, 500])), label="Obstacle_{}".format(i))
        block((1500, 0, 50), (800, 400, 40), rot=(0, -15, 0), label="Ramp")
        navmesh(100)
        spawned = samples(job)
    elif layout == "city-blockout":
        floor(240)
        random.seed(42)
        idx = 0
        for gx in range(-5, 6):
            for gy in range(-5, 6):
                if abs(gx) <= 1 and abs(gy) <= 1:
                    continue  # merkez meydan boş
                h = random.choice([600, 900, 1200, 1800, 2400, 3600])
                block((gx * 2000, gy * 2000, h / 2), (1400, 1400, h), label="Building_{:03d}".format(idx))
                idx += 1
        navmesh(240, 4000)
        spawned = samples(job)
    elif layout == "interior":
        floor(30)
        for (loc, size) in [((0, 1500, 200), (3000, 40, 400)), ((0, -1500, 200), (3000, 40, 400)),
                            ((1500, 0, 200), (40, 3000, 400)), ((-1500, 600, 200), (40, 1800, 400)),
                            ((0, 0, 420), (3000, 3000, 40))]:
            block(loc, size, label="Wall")
        block((-1500, -1050, 350), (40, 900, 100), label="DoorFrame")
        spawn(unreal.PointLight, (0, 0, 350), label="RoomLight")
        navmesh(30, 600)
        spawned = samples(job, origin=(-600, -300))
    elif layout == "vehicle-track":
        floor(400)
        for i, x in enumerate([3000, 8000, 13000]):
            block((x, 0, 60), (1200, 800, 40), rot=(0, -10, 0), label="Ramp_{}".format(i + 1))
        navmesh(400)
    else:
        raise RuntimeError("Bilinmeyen harita düzeni: " + layout)
    return spawned


def main(job):
    map_path = job["map_path"]
    if unreal.EditorAssetLibrary.does_asset_exist(map_path) and not job.get("overwrite"):
        return {"ok": False, "error": "Harita zaten var: " + map_path}

    if job.get("world_partition"):
        ok = LEVELS.new_level_from_template(map_path, "/Engine/Maps/Templates/OpenWorld")
    else:
        ok = LEVELS.new_level(map_path)
    if not ok:
        return {"ok": False, "error": "Unreal yeni seviye oluşturamadı: " + map_path}

    spawned = []
    if job.get("world_partition"):
        if not unreal.GameplayStatics.get_all_actors_of_class(unreal.EditorLevelLibrary.get_editor_world(), unreal.PlayerStart):
            player_start((0, 0, 500))
        spawned = samples(job)
    else:
        lighting()
        player_start()
        spawned += build_layout(job)

    if not LEVELS.save_current_level():
        return {"ok": False, "error": "Seviye kaydedilemedi"}

    # Yükleme testi: kaydedilen haritayı diskten yeniden aç ve içeriğini say.
    loaded = LEVELS.load_level(map_path)
    world = unreal.EditorLevelLibrary.get_editor_world()
    actors = unreal.GameplayStatics.get_all_actors_of_class(world, unreal.Actor) if loaded else []
    starts = unreal.GameplayStatics.get_all_actors_of_class(world, unreal.PlayerStart) if loaded else []
    load_ok = bool(loaded) and len(actors) > 0 and len(starts) > 0
    return {"ok": load_ok, "load_test": load_ok, "map": map_path, "actor_count": len(actors),
            "player_starts": len(starts), "samples": spawned,
            "error": None if load_ok else "Harita kaydedildi ama yeniden yükleme testi geçmedi"}


try:
    _write_result(main(_load_job()))
except Exception as exc:  # noqa: BLE001
    unreal.log_error("[Forge] " + traceback.format_exc())
    _write_result({"ok": False, "error": str(exc), "trace": traceback.format_exc()})

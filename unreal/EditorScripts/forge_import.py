# Unreal Game Forge — Editor içe aktarma betiği.
# UnrealEditor-Cmd.exe <proje>.uproject -run=pythonscript -script=forge_import.py ile çalışır.
# Girdi: FORGE_JOB ortam değişkenindeki JSON. Çıktı: FORGE_RESULT dosyası.
# Başarı yalnızca Unreal'ın gerçekten oluşturduğu nesne yollarına göre raporlanır.
import json
import os
import traceback

import unreal


def _write_result(data):
    path = os.environ.get("FORGE_RESULT")
    if not path:
        unreal.log_error("[Forge] FORGE_RESULT tanımlı değil")
        return
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
    os.replace(tmp, path)


def _load_job():
    with open(os.environ["FORGE_JOB"], encoding="utf-8") as f:
        return json.load(f)


def _fbx_options(kind, skeleton_path):
    ui = unreal.FbxImportUI()
    ui.set_editor_property("automated_import_should_detect_type", False)
    ui.set_editor_property("import_materials", True)
    ui.set_editor_property("import_textures", True)
    if kind == "SkeletalMesh":
        ui.set_editor_property("import_mesh", True)
        ui.set_editor_property("import_as_skeletal", True)
        ui.set_editor_property("import_animations", False)
        ui.set_editor_property("mesh_type_to_import", unreal.FBXImportType.FBXIT_SKELETAL_MESH)
        ui.set_editor_property("create_physics_asset", True)
        if skeleton_path:
            skel = unreal.load_asset(skeleton_path)
            if skel is None:
                raise RuntimeError("İskelet bulunamadı: " + skeleton_path)
            ui.set_editor_property("skeleton", skel)
    elif kind == "Animation":
        if not skeleton_path:
            raise RuntimeError("Animasyon için iskelet (Skeleton) seçilmedi")
        skel = unreal.load_asset(skeleton_path)
        if skel is None:
            raise RuntimeError("İskelet bulunamadı: " + skeleton_path)
        ui.set_editor_property("import_mesh", False)
        ui.set_editor_property("import_as_skeletal", True)
        ui.set_editor_property("import_animations", True)
        ui.set_editor_property("mesh_type_to_import", unreal.FBXImportType.FBXIT_ANIMATION)
        ui.set_editor_property("skeleton", skel)
        ui.set_editor_property("import_materials", False)
        ui.set_editor_property("import_textures", False)
    else:
        ui.set_editor_property("import_mesh", True)
        ui.set_editor_property("import_as_skeletal", False)
        ui.set_editor_property("import_animations", False)
        ui.set_editor_property("mesh_type_to_import", unreal.FBXImportType.FBXIT_STATIC_MESH)
    return ui


def _csv_factory(row_struct_path):
    if not row_struct_path:
        raise RuntimeError("CSV → DataTable için satır yapısı (row struct) seçilmedi")
    struct = unreal.load_object(None, row_struct_path)
    if struct is None:
        raise RuntimeError("Satır yapısı bulunamadı (C++ derlendi mi?): " + row_struct_path)
    factory = unreal.CSVImportFactory()
    settings = factory.get_editor_property("automated_import_settings")
    settings.set_editor_property("import_type", unreal.CSVImportType.ECSV_DATA_TABLE)
    settings.set_editor_property("import_row_struct", struct)
    factory.set_editor_property("automated_import_settings", settings)
    return factory


def main(job):
    results = []
    tasks = []
    meta = []
    for t in job.get("tasks", []):
        r = {"id": t["id"], "ok": False, "imported": [], "error": None}
        results.append(r)
        try:
            if not os.path.isfile(t["filename"]):
                raise RuntimeError("Kaynak dosya yok: " + t["filename"])
            task = unreal.AssetImportTask()
            task.set_editor_property("filename", t["filename"])
            task.set_editor_property("destination_path", t["destination_path"])
            task.set_editor_property("destination_name", t["destination_name"])
            task.set_editor_property("replace_existing", bool(t.get("replace", False)))
            task.set_editor_property("automated", True)
            task.set_editor_property("save", True)
            kind = t.get("kind", "")
            ext = os.path.splitext(t["filename"])[1].lower()
            if ext == ".fbx" and kind in ("SkeletalMesh", "StaticMesh", "Animation"):
                task.set_editor_property("options", _fbx_options(kind, t.get("skeleton")))
            elif kind == "DataTableCsv":
                task.set_editor_property("factory", _csv_factory(t.get("row_struct")))
            tasks.append(task)
            meta.append(r)
        except Exception as e:  # noqa: BLE001 — her görevin hatası ayrı raporlanır
            r["error"] = str(e)

    if tasks:
        unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks(tasks)

    saved_dirs = set()
    for task, r in zip(tasks, meta):
        paths = [str(p) for p in task.get_editor_property("imported_object_paths")]
        r["imported"] = paths
        if paths:
            r["ok"] = True
            saved_dirs.add(task.get_editor_property("destination_path"))
        elif not r["error"]:
            r["error"] = "Unreal içe aktarıcı hiçbir varlık oluşturmadı (logdaki LogFbx/LogInterchange satırlarına bakın)."

    for d in saved_dirs:
        unreal.EditorAssetLibrary.save_directory(d, only_if_is_dirty=False, recursive=True)

    return {"ok": all(r["ok"] for r in results) and len(results) > 0, "tasks": results,
            "error": None if all(r["ok"] for r in results) else "Bazı varlıklar içe aktarılamadı"}


try:
    _write_result(main(_load_job()))
except Exception as exc:  # noqa: BLE001
    unreal.log_error("[Forge] " + traceback.format_exc())
    _write_result({"ok": False, "error": str(exc), "trace": traceback.format_exc()})

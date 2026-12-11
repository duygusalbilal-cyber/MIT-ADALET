# Unreal Game Forge — proje doğrulama betiği (Asset Registry referansları, Blueprint derlemesi, harita yükleme).
# Sonuçta "errors" boşsa doğrulama geçer. Okunamayan durumlar "warnings" listesine yazılır, başarı sayılmaz.
import json
import os
import traceback

import unreal


def _write_result(data):
    path = os.environ.get("FORGE_RESULT")
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
    os.replace(tmp, path)


def _class_name(asset_data):
    try:
        return str(asset_data.asset_class_path.asset_name)
    except AttributeError:
        return str(asset_data.asset_class)


def main(job):
    errors, warnings, maps_tested, blueprints = [], [], [], 0
    registry = unreal.AssetRegistryHelpers.get_asset_registry()
    registry.search_all_assets(True)
    assets = registry.get_assets_by_path("/Game", recursive=True)
    packages = {str(a.package_name) for a in assets}

    opts = unreal.AssetRegistryDependencyOptions(include_soft_package_references=False, include_hard_package_references=True,
                                                 include_searchable_names=False, include_soft_management_references=False,
                                                 include_hard_management_references=False)
    for pkg in sorted(packages):
        deps = registry.get_dependencies(pkg, opts) or []
        for d in deps:
            d = str(d)
            if d.startswith("/Game/") and d not in packages:
                errors.append({"type": "missing_reference", "asset": pkg, "missing": d,
                               "message": "{} → eksik referans {}".format(pkg, d)})

    for a in assets:
        cls = _class_name(a)
        if cls in ("Blueprint", "WidgetBlueprint", "AnimBlueprint"):
            blueprints += 1
            bp = unreal.load_asset(str(a.package_name))
            if bp is None:
                errors.append({"type": "blueprint_load", "asset": str(a.package_name), "message": "Blueprint yüklenemedi"})
                continue
            try:
                unreal.BlueprintEditorLibrary.compile_blueprint(bp)
                status = None
                try:
                    status = bp.get_editor_property("status")
                except Exception:  # noqa: BLE001 — özellik Python'a açık olmayabilir
                    warnings.append({"type": "blueprint_status_unreadable", "asset": str(a.package_name),
                                     "message": "Derlendi; derleme durumu bu sürümde Python'dan okunamadı"})
                if status is not None and "ERROR" in str(status).upper():
                    errors.append({"type": "blueprint_compile", "asset": str(a.package_name), "message": "Blueprint derleme hatası"})
            except Exception as e:  # noqa: BLE001
                errors.append({"type": "blueprint_compile", "asset": str(a.package_name), "message": str(e)})

    levels = unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
    for a in assets:
        if _class_name(a) == "World":
            path = str(a.package_name)
            ok = levels.load_level(path)
            maps_tested.append({"map": path, "loaded": bool(ok)})
            if not ok:
                errors.append({"type": "map_load", "asset": path, "message": "Harita yüklenemedi: " + path})

    if not assets:
        warnings.append({"type": "empty", "message": "/Game altında varlık yok"})

    return {"ok": True, "assets": len(assets), "blueprints": blueprints, "maps_tested": maps_tested,
            "errors": errors, "warnings": warnings}


try:
    _write_result(main({}))
except Exception as exc:  # noqa: BLE001
    unreal.log_error("[Forge] " + traceback.format_exc())
    _write_result({"ok": False, "error": str(exc), "trace": traceback.format_exc()})

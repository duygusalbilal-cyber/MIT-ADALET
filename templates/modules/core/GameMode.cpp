// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#include "{{PROJECT}}GameMode.h"
#include "{{PROJECT}}Character.h"
#include "{{PROJECT}}PlayerController.h"
#include "{{PROJECT}}HUD.h"

A{{PROJECT}}GameMode::A{{PROJECT}}GameMode()
{
	DefaultPawnClass = A{{PROJECT}}Character::StaticClass();
	PlayerControllerClass = A{{PROJECT}}PlayerController::StaticClass();
	HUDClass = A{{PROJECT}}HUD::StaticClass();
}

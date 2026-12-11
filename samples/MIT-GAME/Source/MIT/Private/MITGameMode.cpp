// Unreal Game Forge 0.1.0 tarafından üretildi.
#include "MITGameMode.h"
#include "MITCharacter.h"
#include "MITPlayerController.h"
#include "MITHUD.h"

AMITGameMode::AMITGameMode()
{
	DefaultPawnClass = AMITCharacter::StaticClass();
	PlayerControllerClass = AMITPlayerController::StaticClass();
	HUDClass = AMITHUD::StaticClass();
}

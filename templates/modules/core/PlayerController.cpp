// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#include "{{PROJECT}}PlayerController.h"

void A{{PROJECT}}PlayerController::BeginPlay()
{
	Super::BeginPlay();
	if (IsLocalController())
	{
		FInputModeGameOnly Mode;
		SetInputMode(Mode);
		bShowMouseCursor = false;
	}
}

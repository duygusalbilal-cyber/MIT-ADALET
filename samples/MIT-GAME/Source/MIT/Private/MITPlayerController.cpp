// Unreal Game Forge 0.1.0 tarafından üretildi.
#include "MITPlayerController.h"

void AMITPlayerController::BeginPlay()
{
	Super::BeginPlay();
	if (IsLocalController())
	{
		FInputModeGameOnly Mode;
		SetInputMode(Mode);
		bShowMouseCursor = false;
	}
}

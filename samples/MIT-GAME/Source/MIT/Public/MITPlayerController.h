// Unreal Game Forge 0.1.0 tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/PlayerController.h"
#include "MITPlayerController.generated.h"

UCLASS()
class MIT_API AMITPlayerController : public APlayerController
{
	GENERATED_BODY()

protected:
	virtual void BeginPlay() override;
};

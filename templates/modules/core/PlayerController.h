// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/PlayerController.h"
#include "{{PROJECT}}PlayerController.generated.h"

UCLASS()
class {{API}} A{{PROJECT}}PlayerController : public APlayerController
{
	GENERATED_BODY()

protected:
	virtual void BeginPlay() override;
};

// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "ForgeInteractable.h"
#include "ForgePickupActor.generated.h"

class UStaticMeshComponent;

/** Toplanabilir eşya / ipucu. Envanter modülü varsa eşyayı ekler; görev kimliği verilirse görevi ilerletir. */
UCLASS()
class {{API}} AForgePickupActor : public AActor, public IForgeInteractable
{
	GENERATED_BODY()

public:
	AForgePickupActor();

	virtual void Interact_Implementation(AActor* InstigatorActor) override;
	virtual FText GetInteractionPrompt_Implementation() const override;

	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Forge|Pickup")
	TObjectPtr<UStaticMeshComponent> Mesh;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Pickup")
	FName ItemId = TEXT("Clue");

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Pickup")
	int32 Count = 1;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Pickup")
	FText DisplayName = NSLOCTEXT("Forge", "PickupName", "Ipucu");

	/** Doluysa toplanınca delil olarak kaydedilir (delil modülü gerekir). */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Pickup")
	FName EvidenceId;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Pickup", meta = (MultiLine = true))
	FText Description;

	/** Doluysa toplanınca bu görevin ilerlemesi 1 artar. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Pickup")
	FName QuestId;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Pickup")
	bool bDestroyOnPickup = true;
};

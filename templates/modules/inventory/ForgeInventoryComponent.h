// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "ForgeInventoryComponent.generated.h"

USTRUCT(BlueprintType)
struct FForgeItemStack
{
	GENERATED_BODY()

	UPROPERTY(EditAnywhere, BlueprintReadWrite, SaveGame, Category = "Forge|Inventory")
	FName ItemId;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, SaveGame, Category = "Forge|Inventory")
	int32 Count = 0;
};

DECLARE_DYNAMIC_MULTICAST_DELEGATE(FForgeInventoryChangedSignature);

UCLASS(ClassGroup = (Forge), meta = (BlueprintSpawnableComponent))
class {{API}} UForgeInventoryComponent : public UActorComponent
{
	GENERATED_BODY()

public:
	/** Eşya ekler. Yeni tür için boş slot yoksa false döner. */
	UFUNCTION(BlueprintCallable, Category = "Forge|Inventory")
	bool AddItem(FName ItemId, int32 Count = 1);

	/** Yeterli adet yoksa hiçbir şey çıkarmaz ve false döner. */
	UFUNCTION(BlueprintCallable, Category = "Forge|Inventory")
	bool RemoveItem(FName ItemId, int32 Count = 1);

	UFUNCTION(BlueprintPure, Category = "Forge|Inventory")
	int32 GetCount(FName ItemId) const;

	UFUNCTION(BlueprintPure, Category = "Forge|Inventory")
	TArray<FForgeItemStack> GetItems() const { return Items; }

	UFUNCTION(BlueprintCallable, Category = "Forge|Inventory")
	void SetItems(const TArray<FForgeItemStack>& NewItems);

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Inventory", meta = (ClampMin = "1"))
	int32 MaxSlots = 32;

	UPROPERTY(BlueprintAssignable, Category = "Forge|Inventory")
	FForgeInventoryChangedSignature OnInventoryChanged;

private:
	UPROPERTY(VisibleAnywhere, SaveGame, Category = "Forge|Inventory")
	TArray<FForgeItemStack> Items;
};

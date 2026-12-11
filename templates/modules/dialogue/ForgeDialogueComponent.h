// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "Engine/DataTable.h"
#include "ForgeDialogueComponent.generated.h"

/** Bir diyalog repliği. DataTable satır yapısı olarak CSV'den içe aktarılabilir. */
USTRUCT(BlueprintType)
struct FForgeDialogueLine : public FTableRowBase
{
	GENERATED_BODY()

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Dialogue")
	FText Speaker;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Dialogue", meta = (MultiLine = true))
	FText Line;

	/** Sonraki satırın adı (DataTable) — boşsa diyalog biter. Satır içi listede kullanılmaz. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Dialogue")
	FName Next;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Dialogue", meta = (ClampMin = "0.5"))
	float Duration = 4.f;

	/** Doluysa bu replik gösterilince görev başlar (görev modülü gerekir). */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Dialogue")
	FName QuestToStart;
};

DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FForgeDialogueLineSignature, const FForgeDialogueLine&, Line);
DECLARE_DYNAMIC_MULTICAST_DELEGATE(FForgeDialogueEndedSignature);

UCLASS(ClassGroup = (Forge), meta = (BlueprintSpawnableComponent))
class {{API}} UForgeDialogueComponent : public UActorComponent
{
	GENERATED_BODY()

public:
	UFUNCTION(BlueprintCallable, Category = "Forge|Dialogue")
	void StartDialogue();

	UFUNCTION(BlueprintCallable, Category = "Forge|Dialogue")
	void Advance();

	UFUNCTION(BlueprintCallable, Category = "Forge|Dialogue")
	void StopDialogue();

	UFUNCTION(BlueprintPure, Category = "Forge|Dialogue")
	bool IsActive() const { return bActive; }

	/** Doluysa satırlar buradan okunur (StartRow'dan başlayıp Next ile ilerler). */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Dialogue")
	TObjectPtr<UDataTable> DialogueTable;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Dialogue")
	FName StartRow;

	/** DataTable yoksa sırayla bu replikler kullanılır. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Dialogue")
	TArray<FForgeDialogueLine> InlineLines;

	UPROPERTY(BlueprintAssignable, Category = "Forge|Dialogue")
	FForgeDialogueLineSignature OnLine;

	UPROPERTY(BlueprintAssignable, Category = "Forge|Dialogue")
	FForgeDialogueEndedSignature OnDialogueEnded;

protected:
	virtual void EndPlay(const EEndPlayReason::Type EndPlayReason) override;

private:
	void Present(const FForgeDialogueLine& Line);

	bool bActive = false;
	int32 InlineIndex = 0;
	FName CurrentRow;
	FTimerHandle AdvanceTimer;
};

// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "Subsystems/GameInstanceSubsystem.h"
#include "ForgeEvidenceSubsystem.generated.h"

USTRUCT(BlueprintType)
struct FForgeEvidence
{
	GENERATED_BODY()

	UPROPERTY(EditAnywhere, BlueprintReadWrite, SaveGame, Category = "Forge|Evidence")
	FName EvidenceId;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, SaveGame, Category = "Forge|Evidence")
	FText Title;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, SaveGame, Category = "Forge|Evidence")
	FText Description;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, SaveGame, Category = "Forge|Evidence")
	FDateTime FoundAt;
};

USTRUCT()
struct FForgeEvidenceMatch
{
	GENERATED_BODY()

	UPROPERTY()
	FName A;

	UPROPERTY()
	FName B;

	UPROPERTY()
	FText Conclusion;
};

DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FForgeEvidenceAddedSignature, FName, EvidenceId);
DECLARE_DYNAMIC_MULTICAST_DELEGATE_ThreeParams(FForgeEvidenceComparedSignature, FName, A, FName, B, bool, bMatched);

/** Delil sistemi: toplanan deliller ve tasarımcının tanımladığı eşleşme kurallarıyla karşılaştırma. */
UCLASS()
class {{API}} UForgeEvidenceSubsystem : public UGameInstanceSubsystem
{
	GENERATED_BODY()

public:
	/** Delil ekler. Aynı kimlik zaten varsa false döner. */
	UFUNCTION(BlueprintCallable, Category = "Forge|Evidence")
	bool AddEvidence(FName EvidenceId, const FText& Title, const FText& Description);

	UFUNCTION(BlueprintPure, Category = "Forge|Evidence")
	bool HasEvidence(FName EvidenceId) const;

	UFUNCTION(BlueprintPure, Category = "Forge|Evidence")
	TArray<FForgeEvidence> GetAllEvidence() const { return Evidence; }

	UFUNCTION(BlueprintCallable, Category = "Forge|Evidence")
	void RestoreEvidence(const TArray<FForgeEvidence>& Records);

	/** İki delilin birlikte anlamlı olduğunu tanımlar (sıra önemsiz). */
	UFUNCTION(BlueprintCallable, Category = "Forge|Evidence")
	void RegisterMatch(FName A, FName B, const FText& Conclusion);

	/** İki delil de toplanmış ve kural tanımlıysa true; sonuç metni OutConclusion'a yazılır. */
	UFUNCTION(BlueprintCallable, Category = "Forge|Evidence")
	bool CompareEvidence(FName A, FName B, FText& OutConclusion);

	UPROPERTY(BlueprintAssignable, Category = "Forge|Evidence")
	FForgeEvidenceAddedSignature OnEvidenceAdded;

	UPROPERTY(BlueprintAssignable, Category = "Forge|Evidence")
	FForgeEvidenceComparedSignature OnEvidenceCompared;

private:
	UPROPERTY()
	TArray<FForgeEvidence> Evidence;

	UPROPERTY()
	TArray<FForgeEvidenceMatch> Matches;
};

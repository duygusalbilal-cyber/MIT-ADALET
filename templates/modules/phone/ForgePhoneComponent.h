// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "ForgePhoneComponent.generated.h"

USTRUCT(BlueprintType)
struct FForgePhoneMessage
{
	GENERATED_BODY()

	UPROPERTY(EditAnywhere, BlueprintReadWrite, SaveGame, Category = "Forge|Phone")
	FText From;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, SaveGame, Category = "Forge|Phone")
	FText Body;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, SaveGame, Category = "Forge|Phone")
	bool bRead = false;
};

DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FForgePhoneMessageSignature, const FForgePhoneMessage&, Message);

/** Basit telefon: rehber ve mesaj kutusu. Arayüz HUD üzerinde çizilir. */
UCLASS(ClassGroup = (Forge), meta = (BlueprintSpawnableComponent))
class {{API}} UForgePhoneComponent : public UActorComponent
{
	GENERATED_BODY()

public:
	UFUNCTION(BlueprintCallable, Category = "Forge|Phone")
	void ReceiveMessage(const FText& From, const FText& Body);

	UFUNCTION(BlueprintCallable, Category = "Forge|Phone")
	void TogglePhone();

	UFUNCTION(BlueprintPure, Category = "Forge|Phone")
	bool IsOpen() const { return bOpen; }

	UFUNCTION(BlueprintPure, Category = "Forge|Phone")
	int32 GetUnreadCount() const;

	UFUNCTION(BlueprintPure, Category = "Forge|Phone")
	TArray<FForgePhoneMessage> GetMessages() const { return Messages; }

	UFUNCTION(BlueprintCallable, Category = "Forge|Phone")
	void SetMessages(const TArray<FForgePhoneMessage>& NewMessages);

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Phone")
	TArray<FText> Contacts;

	UPROPERTY(BlueprintAssignable, Category = "Forge|Phone")
	FForgePhoneMessageSignature OnMessageReceived;

private:
	UPROPERTY(SaveGame)
	TArray<FForgePhoneMessage> Messages;

	bool bOpen = false;
};

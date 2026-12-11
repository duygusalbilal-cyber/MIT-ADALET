#pragma once
#include "CoreMinimal.h"
#include "GameFramework/Character.h"
#include "GameFramework/GameModeBase.h"
#include "GameFramework/HUD.h"
#include "GameFramework/SaveGame.h"
#include "MitGame.generated.h"

UCLASS()
class UMitSave : public USaveGame
{
    GENERATED_BODY()
public:
    UPROPERTY(SaveGame)
    int32 Step = 0;
    UPROPERTY(SaveGame)
    int32 Decision = 0;
    UPROPERTY(SaveGame)
    FTransform PlayerTransform;
};

UCLASS()
class AMitPoint : public AActor
{
    GENERATED_BODY()
public:
    AMitPoint();
    UPROPERTY(EditAnywhere, Category="Mission")
    int32 Step = 0;
};

UCLASS()
class AMitCharacter : public ACharacter
{
    GENERATED_BODY()
public:
    AMitCharacter();
    int32 MissionStep = 0;
    int32 Decision = 0;
    FString Message;
    bool bPhone = false;
    FString GetInteraction() const;

protected:
    void SetupPlayerInputComponent(UInputComponent* Input) override;

private:
    AMitPoint* NearbyPoint() const;
    void Forward(float Value);
    void Right(float Value);
    void PadX(float Value);
    void PadY(float Value);
    void Interact();
    void Phone();
    void Save();
    void Load();
    void ChooseWitness();
    void ChooseRecord();
    void Finish(int32 Choice);
    bool WriteProgress() const;
};

UCLASS()
class AMitHud : public AHUD
{
    GENERATED_BODY()
public:
    void DrawHUD() override;
};

UCLASS()
class AMitMode : public AGameModeBase
{
    GENERATED_BODY()
public:
    AMitMode();
};

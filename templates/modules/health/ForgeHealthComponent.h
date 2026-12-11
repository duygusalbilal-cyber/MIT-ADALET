// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "ForgeHealthComponent.generated.h"

class UDamageType;
class AController;

DECLARE_DYNAMIC_MULTICAST_DELEGATE_TwoParams(FForgeHealthChangedSignature, float, NewHealth, float, Delta);
DECLARE_DYNAMIC_MULTICAST_DELEGATE(FForgeDeathSignature);

UCLASS(ClassGroup = (Forge), meta = (BlueprintSpawnableComponent))
class {{API}} UForgeHealthComponent : public UActorComponent
{
	GENERATED_BODY()

public:
	UForgeHealthComponent();

	virtual void GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const override;

	UFUNCTION(BlueprintPure, Category = "Forge|Health")
	float GetHealth() const { return Health; }

	UFUNCTION(BlueprintPure, Category = "Forge|Health")
	bool IsDead() const { return Health <= 0.f; }

	UFUNCTION(BlueprintCallable, Category = "Forge|Health")
	void Heal(float Amount);

	UFUNCTION(BlueprintCallable, Category = "Forge|Health")
	void SetHealth(float NewHealth);

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forge|Health", meta = (ClampMin = "1"))
	float MaxHealth = 100.f;

	UPROPERTY(BlueprintAssignable, Category = "Forge|Health")
	FForgeHealthChangedSignature OnHealthChanged;

	UPROPERTY(BlueprintAssignable, Category = "Forge|Health")
	FForgeDeathSignature OnDeath;

protected:
	virtual void BeginPlay() override;

	UFUNCTION()
	void HandleTakeAnyDamage(AActor* DamagedActor, float Damage, const UDamageType* DamageType, AController* InstigatedBy, AActor* DamageCauser);

	UFUNCTION()
	void OnRep_Health(float OldHealth);

private:
	void ApplyHealth(float NewHealth);

	UPROPERTY(ReplicatedUsing = OnRep_Health, VisibleAnywhere, Category = "Forge|Health")
	float Health = 100.f;
};

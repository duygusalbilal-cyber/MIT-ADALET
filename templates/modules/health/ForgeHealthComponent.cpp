// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#include "ForgeHealthComponent.h"
#include "GameFramework/Actor.h"
#include "Net/UnrealNetwork.h"

UForgeHealthComponent::UForgeHealthComponent()
{
	SetIsReplicatedByDefault(true);
}

void UForgeHealthComponent::GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const
{
	Super::GetLifetimeReplicatedProps(OutLifetimeProps);
	DOREPLIFETIME(UForgeHealthComponent, Health);
}

void UForgeHealthComponent::BeginPlay()
{
	Super::BeginPlay();
	if (AActor* OwnerActor = GetOwner())
	{
		if (OwnerActor->HasAuthority())
		{
			Health = MaxHealth;
			OwnerActor->OnTakeAnyDamage.AddDynamic(this, &UForgeHealthComponent::HandleTakeAnyDamage);
		}
	}
}

void UForgeHealthComponent::HandleTakeAnyDamage(AActor* DamagedActor, float Damage, const UDamageType* DamageType, AController* InstigatedBy, AActor* DamageCauser)
{
	if (Damage <= 0.f || IsDead())
	{
		return;
	}
	ApplyHealth(Health - Damage);
}

void UForgeHealthComponent::Heal(float Amount)
{
	if (Amount > 0.f && !IsDead() && GetOwner() && GetOwner()->HasAuthority())
	{
		ApplyHealth(Health + Amount);
	}
}

void UForgeHealthComponent::SetHealth(float NewHealth)
{
	if (GetOwner() && GetOwner()->HasAuthority())
	{
		ApplyHealth(NewHealth);
	}
}

void UForgeHealthComponent::ApplyHealth(float NewHealth)
{
	const float Old = Health;
	Health = FMath::Clamp(NewHealth, 0.f, MaxHealth);
	OnRep_Health(Old);
}

void UForgeHealthComponent::OnRep_Health(float OldHealth)
{
	if (FMath::IsNearlyEqual(OldHealth, Health))
	{
		return;
	}
	OnHealthChanged.Broadcast(Health, Health - OldHealth);
	if (Health <= 0.f && OldHealth > 0.f)
	{
		OnDeath.Broadcast();
	}
}

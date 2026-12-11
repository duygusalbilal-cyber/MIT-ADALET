// Unreal Game Forge {{FORGE_VERSION}} tarafından üretildi.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Character.h"
#include "InputActionValue.h"
#include "{{PROJECT}}Character.generated.h"

class USpringArmComponent;
class UCameraComponent;
class UStaticMeshComponent;
class UInputAction;
class UInputMappingContext;
// @forge-if interaction
class UForgeInteractionComponent;
// @forge-endif
// @forge-if inventory
class UForgeInventoryComponent;
// @forge-endif
// @forge-if health
class UForgeHealthComponent;
// @forge-endif
// @forge-if phone
class UForgePhoneComponent;
// @forge-endif

/**
 * Oyuncu karakteri. Enhanced Input eylemleri ve eşleme bağlamı çalışma anında oluşturulur;
 * bu yüzden proje .uasset girdi varlığı olmadan da oynanabilir. İsterseniz DefaultMappingContext'e
 * kendi Input Mapping Context varlığınızı atayabilirsiniz.
 */
UCLASS()
class {{API}} A{{PROJECT}}Character : public ACharacter
{
	GENERATED_BODY()

public:
	A{{PROJECT}}Character();

	virtual void SetupPlayerInputComponent(UInputComponent* PlayerInputComponent) override;
	virtual void PawnClientRestart() override;

	/** true: birinci şahıs, false: üçüncü şahıs. Sınıf varsayılanlarında değiştirilebilir. */
	UPROPERTY(EditDefaultsOnly, BlueprintReadOnly, Category = "Forge|Camera")
	bool bFirstPerson = {{FIRST_PERSON}};

	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Forge|Camera")
	TObjectPtr<USpringArmComponent> CameraBoom;

	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Forge|Camera")
	TObjectPtr<UCameraComponent> Camera;

	/** Görsel yer tutucu (silindir). Kendi Skeletal Mesh'inizi atayınca gizleyebilirsiniz. */
	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Forge|Visual")
	TObjectPtr<UStaticMeshComponent> PlaceholderBody;

	/** Doluysa çalışma anında oluşturulan bağlam yerine bu kullanılır. */
	UPROPERTY(EditDefaultsOnly, BlueprintReadOnly, Category = "Forge|Input")
	TObjectPtr<UInputMappingContext> DefaultMappingContext;

// @forge-if interaction
	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Forge")
	TObjectPtr<UForgeInteractionComponent> Interaction;
// @forge-endif
// @forge-if inventory
	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Forge")
	TObjectPtr<UForgeInventoryComponent> Inventory;
// @forge-endif
// @forge-if health
	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Forge")
	TObjectPtr<UForgeHealthComponent> Health;
// @forge-endif
// @forge-if phone
	UPROPERTY(VisibleAnywhere, BlueprintReadOnly, Category = "Forge")
	TObjectPtr<UForgePhoneComponent> Phone;
// @forge-endif

protected:
	void Move(const FInputActionValue& Value);
	void Look(const FInputActionValue& Value);
	void Interact();
	void QuickSave();
	void QuickLoad();
	void TogglePhone();

private:
	void EnsureInputAssets();

	UPROPERTY(Transient)
	TObjectPtr<UInputMappingContext> RuntimeContext;
	UPROPERTY(Transient)
	TObjectPtr<UInputAction> MoveAction;
	UPROPERTY(Transient)
	TObjectPtr<UInputAction> LookAction;
	UPROPERTY(Transient)
	TObjectPtr<UInputAction> JumpAction;
	UPROPERTY(Transient)
	TObjectPtr<UInputAction> InteractAction;
	UPROPERTY(Transient)
	TObjectPtr<UInputAction> QuickSaveAction;
	UPROPERTY(Transient)
	TObjectPtr<UInputAction> QuickLoadAction;
	UPROPERTY(Transient)
	TObjectPtr<UInputAction> PhoneAction;
};

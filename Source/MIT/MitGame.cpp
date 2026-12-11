#include "MitGame.h"
#include "Camera/CameraComponent.h"
#include "Components/CapsuleComponent.h"
#include "Components/InputComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/Canvas.h"
#include "Engine/Engine.h"
#include "EngineUtils.h"
#include "GameFramework/CharacterMovementComponent.h"
#include "GameFramework/SpringArmComponent.h"
#include "InputCoreTypes.h"
#include "Kismet/GameplayStatics.h"
#include "Modules/ModuleManager.h"

IMPLEMENT_PRIMARY_GAME_MODULE(FDefaultGameModuleImpl, MIT, "MIT");

namespace
{
    constexpr int32 FinalStep = 8;
    constexpr float Reach = 250.f;
    const TCHAR* Objectives[] = {
        TEXT("Sahil çıkışında Elif ile görüş."),
        TEXT("Anadolu Sofrası'na gir ve çalışanla konuş."),
        TEXT("Masadaki vapur biletini incele."),
        TEXT("Bileti Elif'e bildir."),
        TEXT("Telefonundaki yeni mesajı aç."),
        TEXT("Rıhtım bürosuna ulaş."),
        TEXT("Delil panosunda bilet ile tanık ifadesini karşılaştır."),
        TEXT("Delil panosunun yanında dosyayı karara bağla."),
        TEXT("Bölüm tamamlandı.")
    };
    const TCHAR* Lines[] = {
        TEXT("Elif: Deniz en son Anadolu Sofrası'ndaydı. Oradan başlayalım."),
        TEXT("Çalışan: Deniz giderken bileti masasında bıraktı. Saat dokuzu geçmişti."),
        TEXT("Bilet: Aynı gece 20.40 seferi. Arka yüzünde rıhtım bürosunun numarası var."),
        TEXT("Elif: Biletin saatini doğruluyorum. Sonucu telefonuna göndereceğim."),
        TEXT("Elif: Bilet 20.38'de okutulmuş. Büroda iki kaydı yan yana koy."),
        TEXT("Rıhtım bürosuna ulaştın. Delil panosu içeride."),
        TEXT("Kayıt ile ifade uyuşmuyor. 1: İfadeyi yeniden al. 2: Bileti önceliklendir.")
    };
}

AMitPoint::AMitPoint()
{
    RootComponent = CreateDefaultSubobject<USceneComponent>(TEXT("Root"));
}

AMitCharacter::AMitCharacter()
{
    bUseControllerRotationYaw = false;
    GetCharacterMovement()->bOrientRotationToMovement = true;
    GetCharacterMovement()->MaxWalkSpeed = 420.f;

    auto* Boom = CreateDefaultSubobject<USpringArmComponent>(TEXT("CameraArm"));
    Boom->SetupAttachment(GetRootComponent());
    Boom->TargetArmLength = 380.f;
    Boom->SocketOffset = FVector(0, 50, 65);
    Boom->bUsePawnControlRotation = true;
    auto* Camera = CreateDefaultSubobject<UCameraComponent>(TEXT("Camera"));
    Camera->SetupAttachment(Boom, USpringArmComponent::SocketName);

    auto* Body = CreateDefaultSubobject<UStaticMeshComponent>(TEXT("Body"));
    Body->SetupAttachment(GetCapsuleComponent());
    Body->SetStaticMesh(LoadObject<UStaticMesh>(nullptr, TEXT("/Engine/BasicShapes/Cylinder.Cylinder")));
    Body->SetRelativeScale3D(FVector(0.44, 0.38, 1.45));
    Body->SetCollisionEnabled(ECollisionEnabled::NoCollision);
}

void AMitCharacter::SetupPlayerInputComponent(UInputComponent* Input)
{
    Super::SetupPlayerInputComponent(Input);
    Input->BindAxis("Forward", this, &AMitCharacter::Forward);
    Input->BindAxis("Right", this, &AMitCharacter::Right);
    Input->BindAxis("LookX", this, &AMitCharacter::AddControllerYawInput);
    Input->BindAxis("LookY", this, &AMitCharacter::AddControllerPitchInput);
    Input->BindAxis("PadX", this, &AMitCharacter::PadX);
    Input->BindAxis("PadY", this, &AMitCharacter::PadY);
    Input->BindAction("Interact", IE_Pressed, this, &AMitCharacter::Interact);
    Input->BindAction("Phone", IE_Pressed, this, &AMitCharacter::Phone);
    Input->BindAction("Save", IE_Pressed, this, &AMitCharacter::Save);
    Input->BindAction("Load", IE_Pressed, this, &AMitCharacter::Load);
    Input->BindKey(EKeys::One, IE_Pressed, this, &AMitCharacter::ChooseWitness);
    Input->BindKey(EKeys::Two, IE_Pressed, this, &AMitCharacter::ChooseRecord);
    Input->BindKey(EKeys::Gamepad_FaceButton_Left, IE_Pressed, this, &AMitCharacter::ChooseWitness);
    Input->BindKey(EKeys::Gamepad_FaceButton_Top, IE_Pressed, this, &AMitCharacter::ChooseRecord);
}

void AMitCharacter::Forward(float Value)
{
    if (Controller && !bPhone)
        AddMovementInput(FRotator(0, Controller->GetControlRotation().Yaw, 0).Vector(), Value);
}

void AMitCharacter::Right(float Value)
{
    if (Controller && !bPhone)
        AddMovementInput(FRotationMatrix(FRotator(0, Controller->GetControlRotation().Yaw, 0)).GetUnitAxis(EAxis::Y), Value);
}

void AMitCharacter::PadX(float Value) { AddControllerYawInput(Value * 100.f * GetWorld()->GetDeltaSeconds()); }
void AMitCharacter::PadY(float Value) { AddControllerPitchInput(Value * 80.f * GetWorld()->GetDeltaSeconds()); }

AMitPoint* AMitCharacter::NearbyPoint() const
{
    const int32 PointStep = MissionStep == 7 ? 6 : MissionStep;
    for (TActorIterator<AMitPoint> It(GetWorld()); It; ++It)
    {
        if (It->Step == PointStep && FVector::DistSquared(It->GetActorLocation(), GetActorLocation()) <= FMath::Square(Reach))
        {
            FHitResult Hit;
            FCollisionQueryParams Params;
            Params.AddIgnoredActor(this);
            if (!GetWorld()->LineTraceSingleByChannel(Hit, GetActorLocation(), It->GetActorLocation(), ECC_Visibility, Params))
                return *It;
        }
    }
    return nullptr;
}

FString AMitCharacter::GetInteraction() const
{
    if (bPhone || MissionStep == 4 || MissionStep >= FinalStep || !NearbyPoint())
        return FString();
    return MissionStep == 7 ? TEXT("1 / 2   Karar ver") : TEXT("E   Etkileşim");
}

void AMitCharacter::Interact()
{
    if (bPhone || MissionStep == 4 || MissionStep >= 7 || !NearbyPoint())
        return;
    Message = Lines[MissionStep++];
    WriteProgress();
}

void AMitCharacter::Phone()
{
    bPhone = !bPhone;
    if (bPhone && MissionStep == 4)
    {
        Message = Lines[MissionStep++];
        WriteProgress();
    }
}

void AMitCharacter::ChooseWitness() { Finish(1); }
void AMitCharacter::ChooseRecord() { Finish(2); }

void AMitCharacter::Finish(int32 Choice)
{
    if (bPhone || MissionStep != 7 || !NearbyPoint())
        return;
    Decision = Choice;
    MissionStep = FinalStep;
    Message = Decision == 1
        ? TEXT("Elif: Tanıkla yeniden görüşeceğiz. Deniz'in dosyası açık kalacak.")
        : TEXT("Elif: Büro kaydını dosyaya ekledim. Kemal devamını Ankara'da ele alacak.");
    WriteProgress();
}

bool AMitCharacter::WriteProgress() const
{
    auto* Data = CastChecked<UMitSave>(UGameplayStatics::CreateSaveGameObject(UMitSave::StaticClass()));
    Data->Step = MissionStep;
    Data->Decision = Decision;
    Data->PlayerTransform = GetActorTransform();
    return UGameplayStatics::SaveGameToSlot(Data, TEXT("IlkIz"), 0);
}

void AMitCharacter::Save() { Message = WriteProgress() ? TEXT("Oyun kaydedildi.") : TEXT("Kayıt yazılamadı."); }

void AMitCharacter::Load()
{
    const auto* Data = Cast<UMitSave>(UGameplayStatics::LoadGameFromSlot(TEXT("IlkIz"), 0));
    if (!Data || Data->Step < 0 || Data->Step > FinalStep || Data->Decision < 0 || Data->Decision > 2 ||
        (Data->Step == FinalStep) != (Data->Decision != 0) || Data->PlayerTransform.ContainsNaN())
    {
        Message = TEXT("Geçerli kayıt bulunamadı.");
        return;
    }
    if (!TeleportTo(Data->PlayerTransform.GetLocation(), Data->PlayerTransform.Rotator()))
    {
        Message = TEXT("Kayıttaki konuma dönülemedi.");
        return;
    }
    MissionStep = Data->Step;
    Decision = Data->Decision;
    bPhone = false;
    Message = TEXT("Kayıt yüklendi.");
}

void AMitHud::DrawHUD()
{
    Super::DrawHUD();
    const auto* Player = Cast<AMitCharacter>(GetOwningPawn());
    if (!Player || !Canvas)
        return;
    UFont* Font = GEngine->GetMediumFont();
    DrawRect(FLinearColor(0.02, 0.035, 0.07, 0.94), 24, 24, FMath::Min(720.f, Canvas->ClipX - 48), 122);
    DrawText(TEXT("MİT  /  GÖLGE HATTI  /  İLK İZ"), FLinearColor(1, 0.23, 0.29), 42, 37, Font);
    DrawText(Objectives[Player->MissionStep], FLinearColor::White, 42, 65, Font);
    DrawText(Player->GetInteraction(), FLinearColor::White, 42, 94, Font);
    DrawText(TEXT("TAB Telefon    F5 Kaydet    F9 Yükle"), FLinearColor::White, 42, 119, Font);
    DrawText(TEXT("Kurgu eseridir. Resmî kurumlarla bağlantısı yoktur."), FLinearColor::White, 42, 155, Font);
    if (Player->bPhone)
    {
        DrawRect(FLinearColor(0.02, 0.035, 0.07, 0.97), 24, 200, FMath::Min(720.f, Canvas->ClipX - 48), 75);
        DrawText(TEXT("TELEFON  /  ELİF ARSLAN"), FLinearColor(1, 0.23, 0.29), 42, 214, Font);
        DrawText(Player->MissionStep >= 5 ? Lines[4] : TEXT("Yeni mesaj yok."), FLinearColor::White, 42, 244, Font);
    }
    DrawText(Player->Message, FLinearColor::White, 42, Canvas->ClipY - 55, Font);
}

AMitMode::AMitMode()
{
    DefaultPawnClass = AMitCharacter::StaticClass();
    HUDClass = AMitHud::StaticClass();
}

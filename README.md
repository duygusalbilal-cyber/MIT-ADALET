# MİT · Gölge Hattı

Unreal Engine 5.9 için kurgusal Türkçe istihbarat oyunu. Bu çalışma İstanbul: İlk İz görevinin prototipidir.

WASD ve fare hareketi ve kamerayı, E etkileşimi, Tab telefonu, 1 ve 2 final kararını, F5 ve F9 kaydı yönetir. Kumandada sol ve sağ çubuk, A, View, X ve Y karşılıkları kullanılabilir.

Proje Windows x64 için Visual Studio araç zinciriyle derlenir. Harita kaynak betiği `Scripts/CreateIlkIz.py` yalnızca harita bulunmadığında Unreal Editor PythonScriptPlugin ile çalıştırılır.

`Scripts/Build-Windows.ps1 -EngineRoot <UE_5.9>` oyun paketini oluşturur. `Scripts/Build-Installer.ps1` gömülü proje arşivi ve SHA-256 manifestiyle kurucuyu derler. Kurucu yeni hedef dizin kullanır ve var olan projeyi korur.

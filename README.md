# SaaSGame-Unity

**SaaSGame** oyununun Godot 4 (GDScript) sürümünden **tamamen Godot bağımsız Unity 6 / C#** yapısına dönüştürülmüş hedef reposudur.

> **Sıfır Godot Kuralı:** Bu repoda `.gd`, `.tscn`, `.tres`, `.import`, `.uid` veya `project.godot` dosyaları bulunmaz.

## Klasör Yapısı

```text
SaaSGame-Unity/
├── UnityProject/
│   ├── Assets/
│   │   ├── Data/               # data/*.json birebir kopyası (22 JSON)
│   │   ├── Art/                # .glb (47) + .png (30) — glTFast ile yüklenir
│   │   ├── Scenes/             # Menu.unity, Main.unity (Faz 7'de bağlanır)
│   │   └── Scripts/
│   │       ├── Core/           # Saf C# (.NET 8 + Unity uyumlu, UnityEngine BAĞIMSIZ)
│   │       │   ├── Sim/        # scripts/sim/ (56 dosya)
│   │       │   └── Office/     # Saf RefCounted office kuralları (15 dosya)
│   │       ├── Adapters/       # Godot API -> Unity 6 ince adaptör katmanı
│   │       ├── Office/         # Node3D/Node/Control kullanan office sınıfları (11 dosya)
│   │       ├── UI/             # scripts/ui/ (52 dosya)
│   │       └── QA/             # scripts/qa/ (12 dosya)
│   ├── Packages/manifest.json  # glTFast + Newtonsoft.Json + uGUI + TextMeshPro
│   └── ProjectSettings/
└── dotnet/
    ├── SaaSGame.Core.csproj    # Core/ klasörünü Colab ve lokalde .NET 8 ile derler
    ├── SaaSGame.Tests.csproj   # xUnit test projesi (174 testin karşılığı)
    └── Tests/
```

## Lokal / Colab Doğrulama

```bash
dotnet build dotnet/SaaSGame.Core.csproj
dotnet test dotnet/SaaSGame.Tests.csproj
```

Migration orkestrasyonu için: [SaaSGame-Migration-Hub](https://github.com/yunuskockan58/SaaSGame-Migration-Hub)

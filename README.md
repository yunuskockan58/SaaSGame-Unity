# İlk Vardiya (SaaSGame)

Kendi bulut şirketini kurup büyüttüğün bir ofis yönetim oyunu. Unity 6000.6.10f1, C#, URP.

## Oyunu açmak

1. Unity Hub'da `UnityProject` klasörünü aç.
2. Bilgisayarda ilk açılışsa üst menüden `SaaSGame > Graphics > Apply Graphics Settings` seçeneğini bir kez çalıştır.
3. `SaaSGame > Oyunu Başlat`.

## Klasörler

| Klasör | İçerik |
|---|---|
| `UnityProject/Assets/Scripts/Core` | Oyunun kuralları ve ekonomisi. Unity'ye bağımlı değildir, tek başına test edilir. |
| `UnityProject/Assets/Scripts/Office` | Ofis sahnesi: eşyalar, çalışanlar, duvarlar, lambalar |
| `UnityProject/Assets/Scripts/UI` | Menüler ve oyun akışı |
| `UnityProject/Assets/Scripts/Adapters` | Görüntü ayarları ve Unity yardımcıları |
| `UnityProject/Assets/Data` | Denge, metin ve katalog verileri (JSON) |
| `UnityProject/Assets/Editor` | Unity menüsündeki araçlar, denetim ve görüntü alma |
| `art` | Ofis modellerini üreten Blender betiği ve hedef görsel |
| `dotnet` | Kural testleri |

## Test

```bash
dotnet test dotnet/SaaSGame.Tests.csproj
```

Unity içinde: `SaaSGame > QA`. Sonuçlar `UnityProject/Logs` klasörüne yazılır.

Kaldığımız yer ve sıradaki işler: [DEVAM.md](DEVAM.md)

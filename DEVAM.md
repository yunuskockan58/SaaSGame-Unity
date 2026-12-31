# Kaldığımız yer (01.01.2027)

Eski sürümden kalanlar temizlendi. Yeni özellik eklemeden önceki durak burası.

## Doğrulama durumu (Windows, Unity 6000.6.10f1, temizlikten sonra)
- .NET çekirdek testleri: 257/257
- Unity EditMode: 18/18, PlayMode uçtan uca oynanış: geçti
- Full Smoke Audit: 115 kontrol geçti, çalışma hatası 0. Görünen 2 derleyici uyarısı (UAC0005) bu oturumun açılış günlüğünden; kodda kaynağı yok, Unity yeniden açılınca 0 olması beklenir (henüz görülmedi).
- Denenmedi: oyunu fareyle elle oynamak.

## Temizlikte kaldırılanlar
- Kullanılmayan `Main.unity` sahnesi, `Scripts/QA`, TextMesh Pro örnekleri, taşıma için yazılmış tek seferlik araçlar.
- Eski kodla çizilen masa, bilgisayar, sunucu ve oda modelleri; yerlerini Blender modelleri aldı. Açılış ekranındaki ofis artık `Office/TitleOffice.cs`.
- Masalardaki kupa, fotoğraf ve not defteri.
- Hiçbir yerden çağrılmayan yaklaşık 180 kod parçası.
- Hepsi `47cdf63` kaydında duruyor, gerekirse geri alınabilir.

## Karar bekleyen
- Eski hikâye bölümleri (9-43 arası aşamalar) hâlâ oyundan ulaşılabiliyor. Bunlar yüzünden görünmeyen eski bir panel çiziliyor ve `Main`, `Menu071`-`Menu080` katman katman duruyor. Kaldırılırsa bu sınıflar birleştirilebilir; eski kayıtlar ve bazı testler etkilenir.

## Yapılacaklar
1. Yukarıdaki karar.
2. Oyunu fareyle elle oyna: yeni şirket, yürüme, zoom, inşa, iş kabul, işe alım, F5/F9.
3. Ofis görünümü: geniş pencereler, dolu sunucu dolapları, karakter çeşitliliği.
4. Büyüme: departmanlar, dinlenme alanı, tuvalet.
5. Çevre (yol, ağaç, binalar) en sona yakın.
6. Windows sürümü en son. `Assets/Data` JSON'ları şu an build'e girmiyor; `StreamingAssets` veya `Resources`'a taşınmalı.

## Görüntü sistemi (dal: art/modern-office)
- URP 17.6 ve Linear renk kullanılıyor. Ayarlar: `Assets/Settings`; yeniden kurmak için `SaaSGame > Graphics > Apply Graphics Settings`.
- Projeyi başka bilgisayarda ilk açışta bu menü bir kez çalıştırılmalı: glTF malzemeleri o an seçili görüntü sistemine göre içe aktarılıyor.
- Genel ışık ve renk tek yerde: `Adapters/RenderLook.cs`. Güneş: `Menu080.CalendarLight`, ortam: `OfficeCourtyard.SetTime`, lambalar: `Office/AreaLamp.cs`, zemin desenleri: `Office/FloorSheets.cs`.
- Oyunu açmak: `SaaSGame > Oyunu Başlat`. Örnek ofis görüntüsü: `SaaSGame > QA > Capture Showcase`.
- Build alınırken shader'lar kodla bulunduğu için (`Shader.Find`) "Always Included Shaders" listesine URP Lit, Particles/Lit ve glTF shader'ları eklenmeli.
- `headset` ve `lamp` satıştan kalktı ama kuralları çekirdekte duruyor: kayıtlar eski satın almaları yeniden oynatarak doğrulanıyor (`Core/Sim/RetiredEquipment.cs`).

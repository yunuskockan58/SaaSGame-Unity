# Kaldığımız yer (01.01.2027)

12 adımlı denetim planının otomatik doğrulama kısmı tamamlandı. Geriye elle oynama ve Godot ile yan yana karşılaştırma kaldı.

## Doğrulama durumu (Windows, Unity 6000.6.10f1)
- .NET çekirdek testleri: 254/254
- Unity EditMode: 18/18
- Unity PlayMode uçtan uca oynanış: geçti
- Full Smoke Audit: 120 kontrol geçti, çalışma hatası 0, JobTempAlloc sızıntısı 0. Görünen 2 derleyici uyarısı düzeltmeden önceki açılış günlüğünden; Unity yeniden açılınca 0 olması beklenir (henüz görülmedi).

## Son oturumda düzeltilenler
- Yönetim ekranında seçili alt sekmenin yazısı okunmuyordu; renkler Godot ile aynı.
- Türkçe harfler, oklar ve simgeler font dosyasına kalıcı eklendi (`SaaSGame > Bake Font Glyphs`).
- `CoreHooks` içindeki UAC0005 uyarısının kaynağı kaldırıldı.
- Birinci şahıs kameraya geçişteki son animatör uyarısı giderildi.
- Testler menüden çalışıyor: `SaaSGame > QA > Run EditMode / PlayMode Tests`. Sonuç: `Logs/QaTestResults.txt`.

## Yapılacaklar
1. Oyunu fareyle elle oyna: yeni şirket, tıklayarak yürüme, tekerlek/trackpad ile zoom, inşa, iş kabul, işe alım, F5/F9, manuel kayıt. Testler gerçek fare tıklamasını denemiyor.
2. `SaaSGame > QA > Capture Screens` görüntülerini (`Logs/Screens`) çalışan Godot sürümüyle karşılaştır.
3. Bağımsız uygulama (build) alınacaksa: `Assets/Data` JSON'ları build'e girmiyor; `StreamingAssets` veya `Resources`'a taşınmalı.

## Görüntü sistemi (dal: art/modern-office)
- URP 17.6 ve Linear renk kullanılıyor. Ayarlar: `Assets/Settings`; yeniden kurmak için `SaaSGame > Graphics > Apply Graphics Settings`.
- Projeyi başka bilgisayarda ilk açışta bu menü bir kez çalıştırılmalı: glTF malzemeleri o an seçili görüntü sistemine göre içe aktarılıyor.
- Genel ışık ve renk tek yerde: `Adapters/RenderLook.cs`. Güneş: `Menu080.CalendarLight`, ortam: `OfficeCourtyard.SetTime`, lambalar: `Office/AreaLamp.cs`, zemin desenleri: `Office/FloorSheets.cs`.
- Oyunu açmak: `SaaSGame > Oyunu Başlat`. Örnek ofis görüntüsü: `SaaSGame > QA > Capture Showcase`.
- Build alınırken shader'lar kodla bulunduğu için (`Shader.Find`) "Always Included Shaders" listesine URP Lit, Particles/Lit ve glTF shader'ları eklenmeli.
- `headset` ve `lamp` satıştan kalktı ama kuralları çekirdekte duruyor: kayıtlar eski satın almaları yeniden oynatarak doğrulanıyor (`Core/Sim/RetiredEquipment.cs`).

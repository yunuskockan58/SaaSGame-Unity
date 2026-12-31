# Kaldığımız yer (31.12.2026)

Antigravity'deki 12 adımlı tam denetim planının M1–M11 adımları bitti, M12 (son doğrulama) sürüyor.
Bu commit hem o ekibin commit'lenmemiş işini hem de aşağıdaki düzeltmeleri içerir.

## Son oturumda düzeltilenler
- **Hızlı kayıt/yükleme (F5/F9):** Çalışan boş arsada eski ofis sınırlarının dışındayken kayıt "başarılı" görünüyor ama açılamıyordu. Konum doğrulaması boş arsayı da kapsıyor (`StudioNavigation.SavedPoint`).
- **Kayıt güvenliği:** Yazılan dosya geri okunup doğrulanıyor; okunamıyorsa başarısız sayılıyor ve önceki kayıt korunuyor.
- **Manuel yuvalar 1–3:** Klasör hiç oluşturulmadığı için kayıt başarısızdı; artık oluşturuluyor.
- **Kayıt yeri:** Çalışma dizini yerine `Application.persistentDataPath`. Hızlı kayıt, kayıt menüsünde de görünüyor.
- Fontta olmayan simgeler (□ görünen ✓ ✕ Ⅱ vb.) desteklenenlerle değiştirildi.
- Sahnede kapalı çalışanlar için animatör uyarıları giderildi.
- PlayMode testi artık oyuncunun gerçek kayıtlarına dokunmuyor.

## Doğrulama durumu
- .NET çekirdek testleri: 254/254 geçti.
- Unity PlayMode uçtan uca test: geçti. Animatör düzeltmesinin son hali bu çalıştırmadan SONRA eklendi; testi yeniden çalıştır.
- Full Smoke Audit: 120 işlev kontrolü geçti, çalışma hatası 0. Toplam FAIL=127: 123 JobTempAlloc + 4 derleyici uyarısı, Editor oturum günlüğünden sayılıyor. Bir kısmı düzeltme öncesinden kalmış olabilir; doğrulanmadı.
- EditMode testleri: 18/18 (Antigravity oturumunda); son değişikliklerden sonra çalıştırılmadı.

## Yapılacaklar
1. Projeyi Unity 6000.6.10f1 ile aç (`UnityProject`), Test Runner'da EditMode ve PlayMode testlerini yeniden çalıştır.
2. Editor'ü yeni açmışken `SaaSGame > QA > Full Smoke Audit` çalıştır; JobTempAlloc hâlâ çıkıyorsa kaynağını bul.
3. `CoreHooks.cs` 339: UAC0005 uyarısı (`AppDomain.GetAssemblies` yerine Unity'nin önerdiği API).
4. `SaaSGame > QA > Capture Screens` ile `Logs/Screens` altına ekran görüntüsü al, Godot sürümüyle yan yana karşılaştır.
5. Oyunu elle oyna: yeni şirket, tıklayarak yürüme, trackpad ile zoom, inşa, iş kabul, işe alım, F5/F9, manuel kayıt.
6. Bağımsız uygulama (build) alınacaksa: `Assets/Data` JSON'ları `Application.dataPath` üzerinden okunuyor, build'e girmez; `StreamingAssets` veya `Resources`'a taşınmalı.

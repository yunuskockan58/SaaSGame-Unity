# Kaldığımız yer (01.01.2027)

Son iş: kendi ürünün, garaj lansmanı ve büyük lansman günü. Ondan önce: raf raf sunucu dolapları, ofis zenginleştirmesi (geniş pencere, tablo, halı, kitaplık, mutfak, tuvalet). Ondan önce: çalışanların canlandırılması (farklı görünüm, jestler, ruh hali balonları). Ondan önce kamera yönleri, duvar ölçüleri, pencere/kapı önizlemesi ve duvar kliması düzeldi.

## Doğrulama durumu (Windows, Unity 6000.6.10f1)
- .NET çekirdek testleri: 267/267 (sırayla çalışır, bkz. `dotnet/Tests/TestOrder.cs`)
- Unity EditMode: 42/42, PlayMode: 5/5 (uçtan uca oynanış, garaj lansmanı, lansman günü, araç çubuğu ve panelde fare tıklaması, duvarı gösterince o duvarın seçilmesi)
- Full Smoke Audit: 171 kontrol geçti, çalışma hatası 0.
- Bütün panel sayfalarının görüntüsü alındı: 1600×900 Türkçe ve 1280×720 İngilizce. Kesilen yazı yok.
- Denenmedi: oyunu bir insanın fareyle baştan sona oynaması.

## Temizlikte kaldırılanlar
- Kullanılmayan `Main.unity` sahnesi, `Scripts/QA`, TextMesh Pro örnekleri, taşıma için yazılmış tek seferlik araçlar.
- Eski kodla çizilen masa, bilgisayar, sunucu ve oda modelleri; yerlerini Blender modelleri aldı. Açılış ekranındaki ofis artık `Office/TitleOffice.cs`.
- Masalardaki kupa, fotoğraf ve not defteri.
- Hiçbir yerden çağrılmayan yaklaşık 180 kod parçası.
- Hepsi `47cdf63` kaydında duruyor, gerekirse geri alınabilir.

## Eski hikâye bölümleri kaldırıldı
- 9. aşamadan sonrası yok; 5. ürün gününden sonra şirket serbest devam eder.
- `Menu072`-`Menu079`, görünmeyen eski panel ve bölüm testleri silindi. Zincir artık `Main` → `Menu071` → `Menu080`.
- Eski kayıtlar açılmayabilir (oyun yayınlanmadı, önemsenmiyor).

## Arayüz (1. ve 2. adım yapıldı)
- Renkler: beyaz paneller, grafit yazı, sakin mavi vurgu (`UI/MenuStyle071.cs` ve ekranlardaki sabit renkler).
- Boyut: `UI/UiDensity.cs` her bloğu bağlı olduğu ekran kenarına doğru 0,82 oranında küçültür. `UiDensity.Keep` bu küçültmeden muaf tutar.
- Üst şerit ve alt araç çubuğu: `UI/OfficeHud.cs` (`Top`, `Dock`). Yeni düğme `OfficeHud.DockButton` ile eklenir.
- Sağ panel: `UI/OfficeManagement.cs` (`Draw`, oran `DrawerScale`). Açılış hareketi `UI/DrawerSlide.cs`; ofisi panelin soluna kaydıran `Office/ViewShift.cs`. Panelin dışına tıklamak kapatır.
- Yazılar: `Adapters/UiHelpers.cs` (`ComfortSize` 14, `SetReadable`, biraz daha kalın harf).
- Görüntü almak: `SaaSGame > QA > Capture Management`. Komut satırında `-shotWidth 1280 -shotLang en -shotDir Klasor` seçenekleri var; sığmayan ve çevrilmemiş yazılar `tight.txt` dosyasına yazılır.

## Çalışanlar
- Görünüm: `Office/CrewLook.cs`. Saç (10), sakal, kıyafet (5), ten, pantolon, ayakkabı, gözlük/kulaklık ve beden kişinin adından ve kimliğinden hesaplanır; kayda yazılmaz. Üst kıyafetin rengi görevi gösterir. Saç ve aksesuar modelleri kodla üretilir (`CrewMeshes`).
- Hareket: `Office/CrewActor.cs`. Hazır animasyonların üstüne jest ekler: düşünme, esneme, göz ovma, başını tutma, yelpazelenme, sevinme, el sallama, telefon, kol kavuşturma, sohbet. Yüz ifadesi ve göz kırpma da burada.
- Balonlar: hangisinin çıkacağını `OfficeCrew.Bubble`, çizimi `Office/LiveFeedback.cs` belirler. Eski ikinci balon sistemi kaldırıldı.
- Boş çalışanlar oyuncunun odalarında dolaşır (`Office/IdleSpots.cs`): pencere önü, iş arkadaşının yanı, boş zemin. Önceden eski garajın sabit noktalarına, yani bina dışına gidiyorlardı.
- Görüntüler: `CaptureUnityScreens.Crew` (dizilim ve jestler), `Showcase` (ofis içinde ekip).

## Ofis zenginleştirmesi
- Modeller `art/office_kit.py` ile üretilir (Blender: `D:/Program Files/Blender`), `Resources/ekipman` içinde durur: `painting_0-2`, `rug_0-2`, `bookshelf`, `kitchen`, `toilet`, `toilet_door`. Fiyat ve ölçü `studio_catalog.json`.
- İnşa çubuğunda yeni "Dekor" grubu var; mutfak, tuvalet ve atıştırmalık "Ekipman" grubunda. Tablo ve halının üç deseni kademe (`tier`) olarak tutulur.
- Halı zemine serilir, üstüne eşya konur ve üzerinde yürünür (`StudioLayout.FloorCovering`). Tablo aplik gibi duvara asılır (`WallPiece`).
- Yan yana pencereler tek büyük cam olur (`StudioScene.WindowJoins`). Pencere aracı tek tıkla 1, 3 veya 5 parça açar (`set_wall_window` içinde `edges`).
- Gerçek etki `WorkstationConditions` içinde: yakındaki dekor en çok +%3,5, odadaki her pencere gündüz +%1 (en çok +%4). Bu değer masanın hızını ve konforunu etkiler.
- Mutfak, atıştırmalık hedefini kullanır ama açlığı daha hızlı giderir ve öğlen de kullanılır. Tuvalete herkes günde yaklaşık iki kez gider (`toilet_after` kayda yazılır); kapı ve ışık `Office/ToiletCabin.cs`. Tuvalet yoksa ceza yoktur.

## Sunucu dolapları
- Dolap boş gelir: kompakt 4U, endüstriyel 8U. İçinde yalnızca takılan cihazlar, alttan başlayarak kendi rafında görünür (`StudioScene.SyncModularRacks`, `Office/RackView.cs`).
- Raf ölçüsü iki yerde aynı olmalı: `art/office_kit.py` içindeki `RU`/`RB` ve `RackView.ShelfHeight`/`FirstShelf`. Cihaz modelleri `unit_*`.
- Dolaba tıkla > "Sunucu tak / çıkar" ya da Altyapı > Rack. Ürün yayına girmeden sunucu takılamaz.
- Eski "Kabinleri Aktar" düğmesi kaldırıldı; dolaba kendiliğinden sunucu ve depolama koyuyordu. `MigrateFromStudio` yalnızca testlerde kullanılıyor.
- İçi dolu dolap satılamaz, silinemez, depoya kaldırılamaz (`rack_filled`); eskiden bu, kaydı geçersiz yapıyordu.
- Ofis sahnesi artık çalışan oyunu okur (`SyncStudio` içinde `StudioSet.Sim = Sim`); önceden ilk açılıştaki boş oyunda kalıyordu.
- Müşteri kapasitesi takılı, açık ve sağlam sunuculardan gelir: her 4 vCPU = 1 müşteri (`ModularRacks.ServerSlots`). Kompakt dolap en çok 3, endüstriyel en çok 6 müşteri taşır (`CloudDatacenter.CabinetCustomers`). Boş dolap kapasite, ısı, gürültü, elektrik gideri ve yıpranma üretmez.
- Eski kayıtlar: kayıtta `rack_servers` yoksa yüklenirken boş dolaplara ücretsiz sunucu konur (`ModularRacks.StockOldCabinets`); müşterisi açıkta kalacaksa dolu dolaplar da tamamlanır.
- Kayıt denetimi içinde sunucu olmayan kat planını yeniden oynattığı için dolabı dolu sayar; bu yalnızca üst sınırdır.

## Kendi ürünün ve garaj lansmanı
- Tasarımın 1., 2. ve 3. adımı yapıldı (`TASARIM_LANSMAN.md`). Garaj lansmanını oyuncu beğendi.
- Kimlik: `Core/Sim/ProductIdentity.cs`, kayıt alanı `product_identity` (ad, simge, renk, tür, kitle). Alan yoksa eski ad "Randevu" görünür. İçinde "Randevu" geçen yeni metinler `sc.Own(...)` ile sarılmalı.
- Kurma ekranı: `UI/ProductSetup.cs`. İş panelindeki "Kendi ürününü kur" ile açılır; yayından sonra "Aboneler" sayfasındaki "Ad ve logo" düğmesi yalnızca ad ve logoyu değiştirir.
- Lansman: `UI/GarageLaunch.cs`. Ürün bitince kendiliğinden açılır; "Sonra" denirse ofiste "Lansmana geç" düğmesi kalır. Para hesabı değişmedi: yalnızca `Activate` ve `CapacityDecision` çağrılır. Yarıda kaydedilen oyun karar anından sürer.
- Kurucu, çalışanların hareketlerini `Office/FounderGesture.cs` ile yapar.
- Tür yalnızca yorumları ve önerilen adı değiştirir; kitle seçiminin oyuna etkisi henüz yok (4. adım). Logo çalışan ekranlarında ve ofis duvarında henüz yok.
- Görüntüler: `CaptureUnityScreens.Launch`.

## Büyük lansman günü
- v1.5, v2.0 ve VeriAkış, ÖdemeKapısı, BulutDepo yayınlarında kendiliğinden açılır. İlk ürünün v1.0'ı garaj lansmanında kalır. Ürün stüdyosu sürümlerinde henüz yok.
- Kurallar `Core/Sim/LaunchDay.cs`: hazırlık (sunucu, hatalar, destek) lansman başında bir kez not edilir, rastgelelik yoktur. Seçimler bekleyen raporun içinde `launch` alanında durur; yarıda kaydedilen oyun sıradaki karardan sürer. Puan = hazırlık + kararlar, 80 sınırı ödülü verir ya da geri alır.
- Karar tutarları: yer kiralama $120, ekip yemeği $60. Süre (20 sn) dolarsa veya "Ekibe bırak" denirse ekip para harcamayan temkinli yolu seçer.
- Sahne `UI/BigLaunch.cs`, toplanan ekip `Office/LaunchCrew.cs`. Yalnız bedenler yürür, çalışan kayıtları değişmez. Sunucu ışıkları `StudioScene.ShownLoad` ile yükü gösterir.
- Yayın sırasında çalışanların kapıya gönderilmesi kaldırıldı (`OfficeCrew.SyncInternal`).
- "Kullanıcı" ve "sunucu doluluğu" sayıları yalnızca gösterim içindir.
- Görüntüler: `CaptureUnityScreens.Showcase` (84_ ve 85_).
- Sürüm hazırlığı: `UI/ProductStudioPanel.cs`, kurallar `Core/Sim/CustomerTaste.cs`. Müşteri beğenisi kitle + amaçtan doğar, her sürümde biraz kayar, rastgelelik yoktur. Sürüm kaydındaki `market` ("small:salon:0") puanı yeniden hesaplamaya yarar; bu alanı olmayan eski sürümler eski hesapla doğrulanır. Beklenen puan ekranda bilerek gösterilmez.
- Yayın günü ve bekleme listesi: kurallar `Core/Sim/ReleasePlan.cs`, kart `UI/ReleaseNews.cs`. Bugün ya da en çok 4 gün sonra, hafta sonu hariç. Her gün hata azalır, listeye kişi eklenir (merak, güven 80+, reklam, son 7 gündeki fuar). Yayında listeden en çok 4 kişi başvurur; sunucuda yer yoksa ya da satış kapalıysa sırada kalır, diğerlerinin yarısı vazgeçer.
- Kayıt alanları isteğe bağlıdır: `product_studio.waiting`, `qa_pending.days`, sürüm kaydında `days`, `waiting`, `wait_leads`. Eski kayıtlar geçerli kalır. Görüntüler: `CaptureUnityScreens.Launch` (86_1…86_8).
- Toparlanma hedefi: `Core/Sim/Comeback.cs`. 55'in altında kalan lansman (stüdyo sürümü ya da bitmiş büyük lansman) 10 iş günlük hedef açar; 70+ puanlı sonraki sürüm güven +3, memnuniyet +6 verir ve en çok 4 destek talebi kapatır. Süre dolarsa ceza yok. Hedef açıkken müşteri görüşmesi saat harcamaz. Hedef sürüm geçmişinden hesaplanır; yalnızca başarı, sürüm kaydında `recovered` olarak saklanır. Ofiste `ComebackCard`. Görüntüler: 87_1…87_4.
- Bilinen küçük kusur: İngilizcede uzun tarih üst şeritte kesiliyor ("Mon, January 11, 20…").
- Kitlenin günlük etkisi (`CustomerTaste.Price/Support/Leads`): küçük işletme %10 az öder, destek x1,25, günde bir başvuru fazla; kurumsal %25 fazla öder, destek x0,75, iki günde bir başvuru, hata cezası iki kat. Yalnızca ilk ürünün abonelerine işler.

## Kamera ve duvarlar
- Kamera: D sağa, A sola, E/Q ve orta tuşla sürükleme de doğru yöne. Yön hesabı `Office/OfficeCamera.cs` içinde `GroundAxes`.
- Bütün duvar ölçüleri tek yerde: `Office/WallView.cs` (duvar 2,40 m, kapı 1,74 m, karakter yaklaşık 1,35 m).
- Kamerayla oda arasında kalan duvar alçak çizilir, arkadakiler tam boy kalır. "Duvar" düğmesi veya T: öndekiler alçak, hepsi açık, hepsi alçak.
- Pencere ve kapı araçları duvarı değil, pencerenin veya kapının kendisini önizler (`StudioScene.OpeningGhost`).
- Küçük klima yalnızca duvara asılır, altındaki zemin boş kalır (`EquipmentRules.WallSide`). Üstünde klima veya aplik olan duvar sökülemez, oraya pencere/kapı açılamaz. Duvarı alçaltılınca klima alçak duvarın üstüne iner.
- Fareyle duvarın üstünü göstermek o duvarı seçer (`Menu080.AimPoint`).
- Görüntüler: `CaptureUnityScreens.Walls`.
- Karar (01.01.2027): oyun tek hikâye üzerinden ilerler, "Sıfırdan Başlangıç". Öbür iki senaryo ("Kriz Devralma", "Yatırımlı Hızlandırıcı") koddan da silindi; başlangıç `Core/Sim/CompanyStart.cs`. Testlerin hazır şirketi `Editor/QaCompany.cs`.

## Önceki adımda düzelen hatalar
- Banka Kredisi sayfasında teklifler hiç görünmüyordu (`List.Duplicate` satırları yanlış türde kopyalıyordu). Aynı kopyalama fuar ve ekonomi geçmişinde de kullanılıyor.
- İnşa çubuğunda "Aplik" düğmesi "R" düğmesinin altında kalıyordu.
- Unity her kapanışta yazı tipindeki hazır harfleri siliyordu; yazı tipinde "Clear Dynamic Data On Build" kapatıldı.

## Yapılacaklar
1. Oyunu fareyle elle oyna: yeni şirket, yürüme, zoom, inşa, iş kabul, işe alım, F5/F9.
2. Ofis görünümü: eklenecek yeni eşyalar.
3. Lansman: büyük lansmanı oyna, sonra `TASARIM_LANSMAN.md` 5. adım (afiş, ses, ince ayar).
4. Büyüme: departmanlar, dinlenme alanı.
5. Çevre (yol, ağaç, binalar) en sona yakın.
6. Cilalı Windows sürümü en son (simge, açılış ekranı). Deneme sürümü hazır, aşağıya bak.

## Görüntü sistemi (dal: art/modern-office)
- URP 17.6 ve Linear renk kullanılıyor. Ayarlar: `Assets/Settings`; yeniden kurmak için `SaaSGame > Graphics > Apply Graphics Settings`.
- Projeyi başka bilgisayarda ilk açışta bu menü bir kez çalıştırılmalı: glTF malzemeleri o an seçili görüntü sistemine göre içe aktarılıyor.
- Genel ışık ve renk tek yerde: `Adapters/RenderLook.cs`. Güneş: `Menu080.CalendarLight`, ortam: `OfficeCourtyard.SetTime`, lambalar: `Office/AreaLamp.cs`, zemin desenleri: `Office/FloorSheets.cs`.
- Oyunu açmak: `SaaSGame > Oyunu Başlat`. Örnek ofis görüntüsü: `SaaSGame > QA > Capture Showcase`.
- Build alınırken shader'lar kodla bulunduğu için (`Shader.Find`) "Always Included Shaders" listesine URP Lit, Particles/Lit ve glTF shader'ları eklenmeli.
- `headset` ve `lamp` satıştan kalktı ama kuralları çekirdekte duruyor: kayıtlar eski satın almaları yeniden oynatarak doğrulanıyor (`Core/Sim/RetiredEquipment.cs`).

## Windows deneme sürümü
- Unity'de `SaaSGame > Windows Sürümünü Hazırla` ya da `BuildGame.Windows` (`-buildOut <klasör>`). Çıktı `Build/SaaSGame/SaaSGame.exe`; `Build/` Git'e girmez. Masaüstünde "SaaSGame (deneme)" kısayolu var. Kod değişince sürüm yeniden hazırlanmalı.
- `Assets/Data` JSON'ları sürümün `SaaSGame_Data/Data` klasörüne kopyalanır; oyun yolu `JsonHelper.DataFolder` ile bulur.
- Çalışırken üretilen malzemelerin (saydam cam, kabartma, ışıma) gölgelendirici türleri hazırlık sırasında geçici `Resources/ShaderKeep` ile korunur. Yeni anahtar kelime kullanan malzeme eklenirse `BuildGame.KeepShaders` listesine de eklenmeli; yoksa yalnızca sürümde bozuk görünür.
- Sınama: `SaaSGame.exe -batchmode -selfCheck <klasör>` ekranları gezer, kaydedip yükler, görüntü bırakır; çıkış kodu hata sayısıdır (`UI/SelfCheck.cs`).
- Sürümün kayıtları `LocalLow/SaaSGame/SaaSGame`, Unity'dekiler `LocalLow/DefaultCompany/UnityProject` klasöründedir; birbirlerini görmezler.

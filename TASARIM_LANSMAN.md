# Tasarım: kendi ürünün ve lansman günü

Durum: 1., 2., 3. ve 4. adım yapıldı; oyuncunun denemesi bekleniyor (02.01.2027). "Toparlanma sürümü" hedefi de yapıldı; sırada 5. adım var.

## Amaç
Oyuncu "bir ürün açıldı" değil, "benim ürünüm yayına çıktı" desin. Ürün, ekip, sunucu ve para aynı anda sahneye çıksın.

## Bugün nasıl
- İlk ürün: $180 ve 3 saat karşılığı "Randevu prototipi hazır" yazısı çıkar (`Shift.Branch`). Seçim yok, ad sabit ("Randevu" yaklaşık 30 yerde geçiyor).
- Yayın: saat durur, puan ve üç yorum içeren bir kart açılır (`ProductPortfolioPanel.Launch`). Ofiste bir şey olmaz.
- Ürün stüdyosu (`ProductStudio`): 4 kaydırıcı, 6 özellik, "Hemen yayınla" / "Cila yap". "Ürün İdeali" düğmesi doğru cevabı verdiği için karar kalmıyor. Cila bitince sürüm sessizce yayınlanıyor.
- Yayının karşılığı küçük: en çok 2 başvuru.

## 1. Ürününü kur
Tek ekran, üç seçim:
- **Ad ve logo:** ad yazılır (boşsa öneri gelir), 12 simge ve 8 renkten logo seçilir.
- **Ne işe yarıyor:** kuaför randevusu, restoran rezervasyonu, klinik takvimi, spor salonu üyeliği.
- **Kime satıyorsun:**

| Kitle | Ne ister | Karşılığı |
|---|---|---|
| Küçük işletme | Kolaylık | Çabuk gelir, az öder, çok destek ister |
| Büyüyen şirket | Hız | Orta |
| Kurumsal | Güvenlik | Geç karar verir, çok öder, hata affetmez |

Logo ürün sayfalarında, çalışan ekranlarında ve ofis duvarında görünür.
VeriAkış, ÖdemeKapısı ve BulutDepo sonraki ürün türleri olarak kalır; onlara da ad ve logo verilir.

## 2. Hazırlık
- Özellik seçimi üç yerle sınırlı. Hepsini almak yok.
- Kaydırıcılar yerine 10 puan dört başlığa dağıtılır. "Ürün İdeali" düğmesi kalkar; yerine müşteriyle görüşme gelir, her görüşme bir ipucu verir.
- Lansman günü oyuncu tarafından seçilir. Beklemek hatayı azaltır ve bekleme listesini büyütür, ama maaşlar işler.
- Pazarlama ve fuar bekleme listesini büyütür.

## 3. Lansman günü (1,5-2 dakika)
1. **Hazırlık:** ekip masaların başında toplanır. Ekranda liste: ürün, hatalar, sunucu, destek.
2. **Geri sayım:** "Yayınla" düğmesine oyuncu basar. 3-2-1, ekranlarda logo.
3. **Dalga:** kullanıcı sayacı döner, sunucu ışıkları yüke göre değişir, yorum balonları yükselir.
4. **Üç karar anı:** hazırlıktaki eksiklerden doğar, rastgele değildir.
   - Sunucu doluyor: geçici kapasite kirala / sıraya al / dayan.
   - Hata çıktı: hemen düzelt / geri al / açıkça duyur.
   - Destek taştı: ekibi desteğe geçir / kurucu telefona geçsin.
   Süre dolarsa ekip kendi kararını verir; oyun durmaz.
5. **Kapanış:** ekip sevinir ya da başını tutar (jestler hazır). Günün manşeti ve üç müşteri yorumu.

"Hızlı geç" seçeneği hep vardır. Ufak güncellemelerde kısa sürüm oynar.

## 4. Sonuç
- Kaynağı gösterilir: hazırlık + kararlar = puan. Oyuncu neden iyi ya da kötü gittiğini görür.
- Bekleme listesinin bir kısmı gerçek müşteriye döner; sunucu yeri yoksa sırada bekler.
- Kötü lansman oyunu bitirmez: güven biraz düşer, "toparlanma sürümü" hedefi açılır.
- Her lansmanın çerçeveli afişi duvara asılabilir (ad, logo, tarih, puan).

## İlk lansman küçüktür
İlk ürün çıktığında oyuncu henüz sunucu takamıyor. Bu yüzden ilki "garaj lansmanı"dır: kurucu tek başına, birkaç müşteri, tek karar. Bugünkü "$120 kapasite kirala / sırada tut" seçimi bu kararın kendisi olur. Kendi sunucusuyla büyük lansman v1.5, v2.0 ve yeni ürünlerle gelir.

## Para dengesi
- İlk lansmanın tutarları aynı kalır ($180 gider, $250 ilk gelir, $120 kapasite, $160 ikinci gelir).
- "Kullanıcı" yalnızca göstergedir (bir müşteri işletme = onlarca kullanıcı). Kapasite ve gelir müşteri üzerinden işlemeye devam eder.

## Yapım sırası
1. Ad, logo, kitle seçimi ve "Randevu" yazan yerlerin oyuncunun adını göstermesi.
2. Garaj lansmanı: geri sayım, sayaç, tek karar, sevinme, sonuç. **Burada dur ve oyna.**
3. Büyük lansman: ekip, sunucu yükü, üç karar.
4. Hazırlık: a) görüşme, 10 puan, 3 özellik, kitlenin etkisi (yapıldı), b) lansman gününü seçme ve bekleme listesi (yapıldı).
5. Afiş, ses, ince ayar.

## Kodda dikkat
- Kayıtlar başvuruları yeniden hesaplayarak doğruluyor (`ProductStudio.MatchesBookingLead`, `OrganicBookingMatches`). Başvuru sayısı veya puan değişirse bunlar da değişmeli.
- Ürün kimlikleri (`booking` vb.) aynı kalır; ad, logo ve kitle ayrı bir kayıt alanında durur. Bu alan yoksa eski ad görünür.
- Jestler `CrewActor` (`Cheer`, `HoldHead`, `Phone`), ışıklar `StudioScene`, baloncuklar `LiveFeedback` üzerinden.

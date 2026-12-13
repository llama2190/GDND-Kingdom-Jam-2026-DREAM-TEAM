# Yapay Zekâ Kullanım Beyanı — Claude oturumu: "Mıknatıs mekaniği ve proje entegrasyonu"

Bu rapor, tek bir Claude sohbet oturumunun kaydına ve proje klasörünün bugünkü durumuna dayanır. Ekibin başka yapay zekâ oturumları ya da araçları bu raporun kapsamında değildir.

## 1. Oturum özeti

- **Araç ve model:** Claude (Anthropic), Claude uygulaması üzerinden, model **Claude Opus 5.5**.
- **Kullanılan bağlantılar:**
  - Miro bağlantısı: ekibin "gamejamhazırlığı" panosunu okumak ve panoya yazmak için.
  - Masaüstü köprüsü: Kadir'in bilgisayarındaki proje klasörüne dosya okuyup yazmak için.
- **Zaman aralığı (İstanbul saati):**
  - Asıl çalışma: 11 Aralık 2026 yaklaşık 20:00 ile 12 Aralık 2026 yaklaşık 04:45 arası.
  - Bu rapor: 13 Aralık 2026 sabahı hazırlandı.
- **Ne için kullanıldı:**
  - Miro panosunu okuyup oyun fikri üzerinde konuşmak.
  - Web prototipi için başka bir yapay zekâ ajanına verilecek promptu yazmak.
  - Karakter görselini ikiye bölmek.
  - Unity'de mıknatıs mekaniği scriptlerini yazmak.
  - Ekipten Finn'in scriptleriyle birleştirmek, "GameBuild" sahnesini kuran bir editör aracı yazmak.
  - Bozuk bir birleştirmeden (merge) çıkan derleme hatalarını düzeltmek, ekip çalışma düzeni önermek.
- **Önemli not:** Bu oturumdan sonra proje büyük ölçüde değişti. Bu oturumda yazılan birçok dosya artık projede yok ya da başkaları tarafından değiştirildi. Ayrıntılar aşağıda.

## 2. Dosya tablosu

| Dosya yolu | Kim yazdı | Ne işe yarıyor | Bugünkü durumu |
|---|---|---|---|
| Assets/Scripts/MagnetCharacter.cs (ilk adı MagnetCharacter1.cs, yapay zekâ yeniden adlandırdı) | Tamamen yapay zekâ | Karakter hareketi, güç tuşu, çek/it rolü (ilk sürüm) | Projede yok |
| Assets/Scripts/MagnetBond.cs | Tamamen yapay zekâ | İki karakterin birbirini çekip yapışması, tek/iki oyuncu modu (ilk sürüm) | Projede yok |
| Assets/Scripts/Magnetic.cs | Tamamen yapay zekâ | Mıknatıslı obje, tel üzerinde kayma (ilk sürüm) | Projede yok |
| Assets/Scripts/Player.cs | Ekip yazdı (Finn), yapay zekâ genişletti; sonra bozuk birleştirmeyi yapay zekâ temizleyip iki sürümü birleştirdi | Oyuncu hareketi, zıplama, güç tuşu | Oturumdan sonra başkası tarafından değiştirilmiş (13.12 03:31). Bugünkü içerikte yapay zekânın yazdığı ne kadar kaldı, **emin değilim** |
| Assets/Scripts/MagneticObject.cs | Ekip yazdı (Finn), yapay zekâ genişletti; bozuk birleştirmeyi yapay zekâ temizledi | Mıknatıslı obje: hangi oyuncudan çekilip itileceği, tel sınırı, menzil | Oturumdan sonra değiştirilmiş (12.12 23:54). Kalan yapay zekâ payı **emin değilim** |
| Assets/Scripts/PlayerBond.cs | Tamamen yapay zekâ | Oyuncuların yakınken birbirini çekmesi, yapışma, E ile karakter değiştirme | Projede yok |
| Assets/Scripts/PlayerAnimation.cs | Tamamen yapay zekâ | Duruma göre animasyon oynatma ve sprite çevirme | Projede yok |
| Assets/Editor/GameBuildSetup.cs | Tamamen yapay zekâ | Menü komutu: animasyon kliplerini ve Animator'ları üretir, GameBuild sahnesini Game.unity'den kurar, kar teması görsellerini yerleştirir | Projede yok |
| Assets/Animations/GameBuild/... | Yukarıdaki script üretti (Kadir çalıştırdıysa) | Karakter animasyon klipleri ve Animator Controller | Klasör var. İçerik ve kaynağı **emin değilim** |
| Assets/Scenes/GameBuild.unity | Game.unity'nin (ekip) kopyası; düzenlemeyi yapay zekânın scripti yaptı, Kadir çalıştırdı | Ana entegrasyon sahnesi | Projede yok |
| Assets/Scenes/Finn.unity, Orkun.unity, Seyid.unity | Game.unity'nin kopyası; kopyalamayı yapay zekâ yaptı | Kişisel çalışma sahneleri | Projede yok |
| Assets/TheBond/** (sprite, arka plan, prop, manifest ve .meta dosyaları) | Görseller ekibe ait. Yapay zekâ sadece ekibin .unitypackage dosyasını projeye açtı | Karakter ve çevre görselleri | Var |
| TheBond_Sprites.unitypackage (proje kökü) | Ekibin paketinin kopyası; açmak için yapay zekâ koydu | Ara dosya | Var |
| karakter_mavi.png, karakter_kirmizi.png (+ "_buyuk" sürümleri) | Ekibin görseli; yapay zekâ ikiye böldü ve büyüttü | Karakter sprite'ları | Projede bu adlarla yok. Sahneye "_buyuk" sürümleri konmuştu |
| Miro panosu "gamejamhazırlığı": "Map design: level plan", "Jam plan" (görev tablosu), "Open questions" çerçeveleri | Tamamen yapay zekâ | Bölüm planı önerisi, görev listesi, açık sorular | Silinip silinmediğini **bilmiyorum** |

Bu oturumda prefab, shader, ayar dosyası ya da web dosyası oluşturulmadı ve değiştirilmedi.

## 3. Kod

- **Mıknatıs çekme/itme:**
  - Fikir ve kurallar ekibin panosundan ve Kadir'den geldi: kırmızı çeker, mavi iter; güç tuşu basılı tutulunca çalışır; karakterlerin küçük, platformun büyük çekim alanı olur.
  - Yapay zekâ ilk sürümü tamamen yazdı (MagnetCharacter, MagnetBond, Magnetic). Sonra Finn'in MagneticObject fikrinin üzerine genişletti: güç tuşu, tel sınırı, kenardan ölçülen menzil.
- **Karakter kontrolü:**
  - Kontrol düzeni panodan geldi (WASD / ok tuşları).
  - Yapay zekâ ilk sürümü yazdı. Sonra Finn'in Player.cs'si esas alındı. Finn'in hareket sistemi (hızlanma, coyote time, jump buffer, yerçekimi çarpanları) Finn'e ait; yapay zekâ buna güç tuşu, tuş ayarı ve yapışma bağlantılarını ekledi.
- **Karakter değiştirme:**
  - E tuşu fikri panodan geldi.
  - Yapay zekâ yazdı. Seçili olmayan karakterin soluklaşması yapay zekânın önerisi.
- **El ele tutuşma / yapışma:**
  - Fikir Kadir'den: karakterler kafadan birleşip el ele tutuşur.
  - Yapay zekâ yazdı (FixedJoint2D ile kilitleme, yapışıkken birlikte hareket). Yapışma anında partner_lift animasyonunun kullanılması yapay zekânın önerisi.
- **Animasyon oynatma:** Yapay zekâ yazdı. Animasyon kareleri ekibe ait.
- **Sahne kurulum aracı (GameBuildSetup):** İsteği Kadir verdi, yapay zekâ tamamen yazdı.
- **Kamera, kapı ve bölüm geçişi, menü, giriş sinematiği:** Bu oturumda yapay zekâ yazmadı. Button.cs (kapı açma) ekipten.
- Bu oturumda denenip sonra Kadir'in isteğiyle kaldırılan özellikler: S ile yön değiştirme, yöne göre çekme/itme kuralı, zemin kontrolü.

## 4. Görsel

- **Bu oturumda yapay zekâ ile yeni görsel üretilmedi.**
- Yapay zekâ ekibin karakter görselini Python ile ikiye böldü ve piksel büyütme yaptı. Çizim değişmedi.
- Kurulum scripti, ekibin sprite'larını sahnede yerleştirdi:
  - Zemin, platform, buton ve arka plan için hangi sprite'ın kullanılacağını yapay zekâ önerdi. Kar temasını Kadir seçti.
  - Animasyon klipleri ekibin karelerinden script ile oluşturuldu.
- TheBond sprite paketinin nasıl üretildiği bu oturumda konuşulmadı: **emin değilim.**

## 5. Ses

Bu oturumda yapay zekâ ile müzik ya da ses efekti üretilmedi.

## 6. Metin

- **Web prototipi promptu:** Yapay zekâ, copyg.tech web prototipi için başka bir yapay zekâ ajanına verilecek promptu yazdı. O prototipin yapılıp yapılmadığını ve kullanılıp kullanılmadığını **bilmiyorum.**
- **Miro:** Yapay zekâ panoya İngilizce bölüm planı, görev tablosu ve açık soru notları yazdı.
- Oyunun adı ("THE BOND" jam teması), hikâye, GDD, slayt ve itch.io metni bu oturumda yazılmadı.
- Kod içindeki Türkçe yorumlar ve kurulum talimatları yapay zekâya ait.

## 7. Fikir ve tasarım kararları

**Ekipten gelenler (Miro panosu ve Kadir):**
- Mıknatıs teması, iki oyuncu, biri çeker biri iter.
- Mekanik listesi:
  - Platform çekme/itme
  - Mermi itme
  - Zemini iterek yükselme
  - Oyuncuların birbirini çekip itmesi
- "Biri dururken diğeri hareket eder" kuralı.
- Kontroller ve E ile karakter değiştirme.
- Ekipten diğer kararlar:
  - Diken engeli, Unity ile WebGL prototip, copyg.tech.
  - Kafadan birleşip el ele tutuşma.
  - Space basılı tutunca güç.
  - Aynı klavyede iki oyuncu ve tek oyunculu sürüm.
  - Mavi iter, kırmızı çeker.
  - Karakterlerin küçük, platformların büyük çekim alanı.
  - Finn'in script fikrinin esas alınması.
  - Kar teması, ekip rolleri, kişisel sahneler.
- Karakter tasarımı ekibe ait.

**Yapay zekânın önerdiği ve ekibin kabul ettiği:**
- Kar teması görsel eşleştirmesi: Bidirectional metal platform, tek parça kar zemini.
- Kişisel sahne + prefab + Plastic'te kilitleme çalışma düzeni. Ne kadar uygulandığını **bilmiyorum.**
- Kırmızı karakterin güç tuşu olarak Right Shift.
- Yapışma için FixedJoint2D, karakterler arası çekim alanı varsayılanı 1.5 birim.

**Yapay zekânın önerdiği ama kabul edilmediği ya da sonucu bilinmeyen:**
- Miro'daki 5 bölümlük plan. Kadir panoya izinsiz ekleme yapılmasını istemedi.
- Sonsuz tırmanış, arena ve roguelike gibi alternatif konseptler.
- Sapan ve yörünge mekanikleri.
- "İlk tutan kazanır" kuralı.

Bunlardan herhangi birinin oyuna girip girmediğini **bilmiyorum.**

## 8. Hata ayıklama ve entegrasyon

Yapay zekânın bulduğu ve düzelttiği:
- **Script bağlanamıyordu:** MagnetCharacter1.cs dosya adı ile sınıf adı uyuşmuyordu. Yeniden adlandırıldı.
- **NullReference hatası:** Bond objesinin karakter alanları boştu. Kurulum yönlendirmesi yapıldı, açıklayıcı hata mesajı eklendi.
- **Karakterler iç içe giriyordu:** Yapışma kodu değiştirildi.
- **Boyut ve oran hatası:** Kar teması görselleri kötü yerleşmişti. Kurulum scripti, collider'lara dokunmayacak şekilde yeniden yazıldı.
- **Bozuk birleştirme:** Player.cs ve MagneticObject.cs'deki bozuk birleştirmeden çıkan derleme hataları (CS1002) ve Rigidbody2D/Player tip uyuşmazlığı uyarıları giderildi. İki dosya, Finn'in ve yapay zekânın sürümlerinin özellikleriyle temiz biçimde yeniden yazıldı.
- **Yapışma hiç çalışmayacaktı:** Oyuncular birbirinin içinden geçtiği için temas kontrolü çalışmıyordu. Mesafe kontrolüne geçildi.

Yapay zekânın fark edip bildirdiği:
- Assets/Scenes klasörünün diskte silinmiş olduğu. Plastic'te geri alma yolu anlatıldı, yapay zekâ dosyaya dokunmadı.
- Button.cs için "Player" tag'inin gerekli olduğu.

Unity'yi yapay zekâ çalıştırmadı. Tüm testleri Kadir yaptı.

## 9. Harici kaynaklar

- **Unity paketleri:** Unity Input System ve URP 2D projede zaten vardı, yapay zekâ bunları kullandı. Yeni paket, kütüphane, font ya da ses eklenmedi.
- **Sprite paketi:** "The Bond – Sprite Only 32x32-64x64" (.unitypackage) ekipten geldi. Kaynağı ve lisansı **emin değilim.**

## 10. Kısa beyan

Bu oturumda Claude (Anthropic, Claude Opus 5.5) yardımcı kodlama aracı olarak kullanıldı. Oyun fikri, mekanik kuralları, kontroller, karakter ve çevre görselleri ekibe aittir. Claude, ekibin belirlediği kurallara göre mıknatıs çekme/itme, karakter değiştirme, karakterlerin yapışıp el ele tutuşması ve animasyon oynatma scriptlerini yazdı; ekip üyesinin Player ve MagneticObject scriptlerini genişletti ve birleştirme hatalarını düzeltti. Ayrıca sahne kurulumu için bir editör aracı yazdı ve ekibin hazır sprite'larını yerleştirdi. Bu oturumda yapay zekâ ile görsel ya da ses üretilmedi. Bu oturumda yazılan kodun bir kısmı sonradan ekip tarafından değiştirildi ya da kaldırıldı.

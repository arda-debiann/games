# OYUN: Element Arenası

Ateş, Su, Toprak ve Hava karakterlerinin birbiriyle savaştığı mobil PvP oyunu (Unity 6 + URP).
Oyun tasarımı: [Docs/OyunTasarimi.md](Docs/OyunTasarimi.md)

## Nasıl açılır?

1. **Unity Hub**'ı aç, **Unity 6** (6000.x LTS) sürümünü kur. Kurarken **Android Build Support** modülünü de seç.
2. Bu depoyu bilgisayarına indir (GitHub Desktop ile "Clone" ya da "Code > Download ZIP").
3. Unity Hub > **Add > Add project from disk** > indirdiğin klasörü seç. Sürüm sorarsa Unity 6'yı seç.
4. Proje ilk açıldığında kendini otomatik kurar (URP ayarları, `Assets/Scenes/Arena.unity` sahnesi).
   Bir şey eksik görünürse üst menüden **OYUN > Projeyi Kur**'a tıkla.
5. **Arena** sahnesini aç ve **Play** (▶) düğmesine bas.

**Plan B:** Otomatik kurulum hata verirse Unity Hub'da **New Project > Universal 3D** şablonuyla boş bir proje aç,
bu depodaki `Assets/Scripts` klasörünü o projenin `Assets` klasörüne kopyala ve Play'e bas.

## Kontroller (omuz üstü nişancı tarzı)

| | Telefon | Bilgisayar |
|---|---|---|
| Yürüme | Sol alttaki joystick | WASD / ok tuşları |
| Etrafa bakma / nişan | Ekranın sağ tarafında parmağı kaydır | Fare (oyuna tıklayınca fare kilitlenir, Esc bırakır) |
| Temel saldırı | Büyük düğme (basılı tut = seri atış) | Sol tık (basılı tut) / J / 1 |
| Özel yetenek | Sol düğme | Sağ tık / E / K / 2 |
| Ulti | Üst düğme | Q / L / 3 |
| Zıplama | ▲ düğmesi | Boşluk |

Ortadaki nişangâh rakibin üstüne gelince kırmızı olur, vurunca X işareti çıkar.
Sağ üstteki **Kalite** düğmesi efektleri azaltır (zayıf ekran kartı / eski telefon için).

## Gerçek modeller, animasyonlar ve dokular (CC0, ücretsiz)

Oyun şu klasörlerde dosya bulursa onları kullanır, bulamazsa geçici görünüme döner:

| Ne | Nereye | Not |
|---|---|---|
| Karakter modeli (FBX, insansı iskelet) | `Assets/ThirdParty/Characters/` | Adında fire/water/earth/air geçerse o elementin olur |
| Animasyonlar (FBX) | `Assets/ThirdParty/Animations/` | idle, run, jump, punch/spell, hit, death isimlerinden tanınır |
| Zemin dokuları | `Assets/Resources/Oyun/Textures/` | `grass_diff`, `grass_nor`, `dirt_diff`, `dirt_nor`, `rock_diff`, `rock_nor` |
| Gökyüzü (HDRI) | `Assets/Resources/Oyun/Sky` | Panorama doku |
| Kaya modeli | `Assets/Resources/Oyun/Props/Rock` | yoksa kodla kaya üretilir |

Modelleri koyduktan sonra menüden **OYUN > Karakter Modellerini Hazırla**'ya tıkla.

## Kod yapısı

```
Assets/Scripts/
  Core/        Maç akışı, arena, kamera, kalite ayarı, otomatik başlatma
  Combat/      Savaşçı (can, hareket, durumlar), yetenek sistemi, mermiler, alan saldırıları
  Characters/  4 karakterin yetenek değerleri (CharacterRoster) ve geçici görünümleri
  Controls/    Joystick, yetenek düğmeleri, oyuncu kontrolü, bot yapay zekası
  UI/          Arayüz (can barları, karakter seçimi, sonuç ekranı)
  VFX/         Kodla üretilen geçici efektler (parçacık, ışık, kamera sarsıntısı)
  Editor/      İlk açılışta otomatik proje kurulumu
```

- **Denge ayarı:** Hasar, bekleme süresi vb. değerler `Characters/CharacterRoster.cs` içinde.
- **Element üstünlüğü:** `Core/Element.cs` (Su > Ateş > Hava > Toprak > Su).
- Karakter modelleri ve efektler şimdilik **geçici** (basit şekiller + kodla parçacıklar). Gerçek modeller gelince
  sadece `CharacterVisual.cs` ve `VfxFactory.cs` değişecek.

## Yol haritası

- [x] Bota karşı oynanabilir ilk sürüm
- [ ] Gerçek karakter modelleri + animasyon
- [ ] Daha kaliteli efektler ve ses
- [ ] Online PvP (öneri: Photon Fusion)
- [ ] Menü, eşleşme, sıralama

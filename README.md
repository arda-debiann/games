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

## Kontroller

| | Telefon | Bilgisayar (test) |
|---|---|---|
| Yürüme | Sol alttaki joystick | WASD / ok tuşları |
| Temel saldırı | Büyük düğme | J veya 1 |
| Özel yetenek | Sol düğme | K veya 2 |
| Ulti | Üst düğme | L veya 3 |

Sağ üstteki **Kalite** düğmesi efektleri azaltır (zayıf ekran kartı / eski telefon için).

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

# OYUN: Element Arenası (çalışma adı)

> Kısa oyun tasarım belgesi, sürüm 0.1. **(tahmin)** yazan yerler benim önerim; değiştirmek istersen söylemen yeterli.

## 1. Oyunun özü

Mobil, gerçek zamanlı **1v1 PvP** savaş oyunu. Her oyuncu dört elementten birini yöneten bir karakter seçer: **Ateş, Su, Toprak, Hava**. Küçük bir arenada, elementine özel yeteneklerle (ateş topu, su dalgası, deprem, kasırga...) rakibini yenmeye çalışır.

- Kamera: yukarıdan, hafif eğik açı (mobilde en rahat görünüm).
- Maç süresi: 3 raunt, en fazla ~5 dakika **(tahmin)**.
- İlk sürüm: bota karşı oynanır. Online PvP ikinci aşamada eklenecek.

## 2. Element üstünlüğü (taş-kağıt-makas mantığı)

Her element birine karşı güçlü, birine karşı zayıf. Güçlü olduğu elemente **%25 fazla** hasar verir **(tahmin)**.

```
Su  →  Ateşi söndürür
Ateş →  Havayı yakar
Hava →  Toprağı aşındırır
Toprak → Suyu emer
```

## 3. Karakterler ve yetenekler

Her karakterin 3 yeteneği var: **1) temel saldırı**, **2) özel yetenek**, **3) güçlü (ulti) yetenek**. Değerler ilk denemelik, oynadıkça dengeleriz.

### Kor (Ateş): saldırgan, yüksek hasar
| Yetenek | Ne yapar | Bekleme |
|---|---|---|
| Ateş Topu | Hızlı ateş topu fırlatır, isabet edince 3 sn yakar | 0,6 sn |
| Alev Halkası | Çevresinde alev patlaması, yakındaki rakibi geri iter | 6 sn |
| Meteor | Rakibin bulunduğu yere 1 sn sonra meteor düşer, büyük hasar | 12 sn |

### Dalga (Su): kontrol ve iyileşme
| Yetenek | Ne yapar | Bekleme |
|---|---|---|
| Su Mermisi | Su mermisi, rakibi 2 sn yavaşlatır | 0,6 sn |
| Gelgit Dalgası | Önündeki geniş alana dalga, rakibi uzağa iter | 7 sn |
| Şifa Pınarı | Kendi canını yeniler | 14 sn |

### Kaya (Toprak): dayanıklı tank
| Yetenek | Ne yapar | Bekleme |
|---|---|---|
| Kaya Fırlat | Yavaş ama ağır kaya | 0,9 sn |
| Deprem | Çevresinde yer sarsılır, rakip 1,2 sn sersemler | 8 sn |
| Taş Kalkan | 4 sn boyunca aldığı hasar yarıya iner | 12 sn |

### Esinti (Hava): hızlı ve kaçamak
| Yetenek | Ne yapar | Bekleme |
|---|---|---|
| Rüzgar Bıçağı | Çok hızlı, düşük hasarlı bıçak | 0,45 sn |
| Rüzgar Atılımı | Baktığı yöne hızla atılır (kaçmak/yaklaşmak için) | 4 sn |
| Kasırga | Rakibin yerinde kasırga, rakibi merkeze çeker ve hasar verir | 11 sn |

## 4. Kamera ve kontroller (omuz üstü nişancı tarzı)

- **Kamera:** karakterin arkasında, hafif sağ omzunun üstünde (FPS değil, karakter görünür).
- **Nişan:** ekranın ortasında nişangâh var. Yetenekler nişangâhın gösterdiği yere gider. Meteor ve kasırga nişangâhın gösterdiği yere düşer.
- **Telefon:** sol alt joystick ile yürüme, ekranın sağ tarafında parmak kaydırarak bakma, sağ altta 3 yetenek + zıplama düğmesi.
- **Bilgisayar:** WASD yürüme, fare ile bakma, sol tık temel saldırı, sağ tık özel yetenek, Q ulti, boşluk zıplama.
- **Arena:** açık çimenlik bir vadi, etrafı tepelerle çevrili, siper olarak kaya kümeleri.

## 5. Maç akışı

1. **Karakter seçimi:** 4 elementten biri seçilir. Bot rastgele başka bir element alır.
2. **Geri sayım:** 3-2-1-SAVAŞ!
3. **Raunt:** 90 saniye. Canı sıfıra düşen kaybeder. Süre biterse canı çok olan kazanır.
4. **Maç:** 2 raunt kazanan maçı alır (3 rauntun en iyisi).
5. **Sonuç ekranı:** "Tekrar oyna" veya "Karakter değiştir".

## 6. Görsellik ve performans

- **Unity 6 + URP** (mobil için en uygun görüntü hattı).
- Efektler ilk aşamada kodla üretilen parçacık efektleri (geçici). Sonra gerçek efekt paketleri/çizimler eklenecek.
- Hafif "bloom" (ışık parlaması) ile ateş, su, rüzgar efektleri daha canlı görünür.
- Hedef: orta seviye telefonlarda 60 FPS. Senin bilgisayarındaki zayıf ekran kartı (Radeon 610M) için oyunda **"Düşük kalite"** modu var (bloom ve gölge kapanır).

## 7. Sonraki adımlar (yol haritası)

1. **Şimdi:** Bota karşı oynanabilir ilk sürüm (bu PR).
2. Gerçek karakter modelleri ve animasyonlar (Mixamo gibi ücretsiz kaynaklar veya satın alınan paket).
3. Daha güzel efektler (Unity Asset Store'dan efekt paketi veya Shader Graph ile özel efektler).
4. Ses ve müzik.
5. **Online PvP:** Önerim **Photon Fusion** (mobil PvP için hazır sunucu altyapısı, başlangıçta ücretsiz katman var). Alternatif: Unity Netcode for GameObjects + Unity Relay.
6. Ana menü, eşleşme, sıralama, karakter geliştirme.

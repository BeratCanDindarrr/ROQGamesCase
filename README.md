# ROQ Games · Game Developer Case

Bu Unity projesinde dört kısa oyun etkileşimi üzerinde çalıştım. Her sahnede aynı soruya odaklandım. Oyuncu, yaptığı hareketin sonucunu ekrandaki hareketten ve sesten ne kadar iyi anlayabiliyor?

## Oynanış videoları

### 01 · Fit the Shape

Trambolinden tambura, ilk atıştan finale · 0:19

https://github.com/user-attachments/assets/20a4de52-b99f-4c2b-96aa-f7c522ef01f6

### 02 · Block Hole

Blokların yerleştirilmesi ve parçalanması · 0:24

https://github.com/user-attachments/assets/ab7bb2d0-1ca5-4f12-a985-a368c6a1e32a

### 03 · Stickerdom

Çıkartmaların soyulması ve albümün tamamlanması · 0:32

https://github.com/user-attachments/assets/aa366b07-189b-4671-ab6f-d2f42cef2047

### 04 · Buca

Disk atışları, zincirleme çarpışmalar ve gol · 1:11

https://github.com/user-attachments/assets/8f6a03ff-bbc5-4e85-a3b1-95ea76850772

## Sahneler ve kontroller

Projeyi Unity Hub üzerinden **Unity 6000.3.11f1** ile açın. Aşağıdaki sahnelerden birini seçip **Play** düğmesine basın. Dikey ekran için Game görünümünde **9:16** kullanabilirsiniz. Sahneyi yeniden başlatmak için **R** tuşuna veya sağ üstteki tekrar düğmesine basın.

| Sahne | Nasıl oynanır? | Tasarım odağı |
|---|---|---|
| [01 · Fit the Shape](Assets/Case1_FitTheShape/Scenes/FitTheShape.unity) | İki sütundan birinin en öndeki şekline dokunun. Eşleşme yoksa şekil trambolinde bekler. | Yayın sıkışması, fırlatma ve şeklin yuvaya oturduğu andaki tepki. |
| [02 · Block Hole](Assets/Case2_BlockHole/Scenes/BlockHole.unity) | Bloğu sürükleyip eşleşen deliğin üzerinde bırakın. | Sürüklerken hissedilen direnç, parçaların deliğe çekilmesi ve zeminin kapanması. |
| [03 · Stickerdom](Assets/Case3_Stickerdom/Scenes/Stickerdom.unity) | Sayfadaki çıkartmalara dokunarak kategori kartlarını tamamlayın. | Kâğıdın kıvrılması, karta temas ve tamamlanan resmin piksellere ayrılması. |
| [04 · Buca](Assets/Case4_Buca/Scenes/Buca.unity) | Atış yönünün tersine sürükleyip bırakın. Yeşil blokların tümüne temas ettikten sonra diski açılan deliğe gönderin. | Diskin hızını hissettiren kayma sesi, sekmeler ve zincirleme çarpışmalar. |

## Geliştirme süreci ve yapay zekâ kullanımı

- **Kod** — Dört oyunun oynanış kodunun büyük çoğunluğunu Claude yazdı. Kod inceleme, yeniden düzenleme ve Unity testlerinde Codex de kullanıldı.
- **Görseller** — Görsel üretim ve iyileştirme sürecinde GPT-6.3 Astra kullanıldı.
- **Ses** — Ses tasarımında yerel dil modellerinden, Stable Audio Open 1.0 ile yerelde üretilen efektlerden ve hazır ses kayıtlarından yararlandım. Bazı efektleri de dalga biçimleri ve filtrelenmiş gürültüyle sentezledim.

Ses kaynakları ve lisans notları her sahnenin kendi klasöründe yer alıyor. [Fit the Shape](Assets/Case1_FitTheShape/Audio/LICENSES.md) · [Block Hole](Assets/Case2_BlockHole/Audio/LICENSES.md) · [Stickerdom](Assets/Case3_Stickerdom/Audio/LICENSES.md) · [Buca](Assets/Case4_Buca/Audio/LICENSES.md)

## Bir sonraki iyileştirme

En iyi sonuca ulaşmak için biraz daha çalışmak istediğim alan **ses tasarımı**. Özellikle Stickerdom'da kâğıt sesinin ödül notaları altında kaybolmaması, Buca'da ise kayma sesinin darbeleri bastırmaması önemli. Bir sonraki adım, dört sahnenin ses seviyelerini telefon hoparlöründe ve kulaklıkta karşılaştırmak, ardından üst üste gelen efektlerin seviyelerini ve zamanlamasını ayarlamak.

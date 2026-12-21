# ROQ Games · Game Developer Case

Bu Unity projesinde dört kısa oyun etkileşimi üzerinde çalıştım. Her sahnede aynı soruya odaklandım. Oyuncu, yaptığı hareketin sonucunu ekrandaki hareketten ve sesten ne kadar iyi anlayabiliyor?

## Oynanış videoları

Tam kaydı sesli izlemek için önizlemeye veya altındaki MP4 bağlantısına tıklayın.

| Fit the Shape | Block Hole | Stickerdom | Buca |
|:---:|:---:|:---:|:---:|
| [![Şekillerin trambolinden tambura sıçraması](GithubVideos/fit-the-shape.gif)](GithubVideos/fit-the-shape.mp4) | [![Renkli bloğun hedefte parçalanması](GithubVideos/block-hole.gif)](GithubVideos/block-hole.mp4) | [![Çıkartmanın sayfadan soyulup karta yerleşmesi](GithubVideos/stickerdom.gif)](GithubVideos/stickerdom.mp4) | [![Diskin pistteki bloklara çarpması](GithubVideos/buca.gif)](GithubVideos/buca.mp4) |
| [▶ MP4 · 0:19](GithubVideos/fit-the-shape.mp4) | [▶ MP4 · 0:24](GithubVideos/block-hole.mp4) | [▶ MP4 · 0:32](GithubVideos/stickerdom.mp4) | [▶ MP4 · 1:11](GithubVideos/buca.mp4) |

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

# ROQ Games · Game Developer Case

**[Türkçe](#türkçe) · [English](#english)**

**Unity 6000.3.11f1 · URP · DOTween · Input System**

## Türkçe

ROQ Games için hazırladığım bu çalışmada dört kısa etkileşime odaklandım. Bir şeklin yuvasına oturması, bir bloğun kırılması, kâğıdın yüzeyden ayrılması ve diskin deliğe düşmesi farklı ağırlık ve temas hisleri gerektiriyor. Her sahnede hareketin ritmini, kamera tepkisini ve sesi bu ana göre ayarladım.

### Projeyi çalıştırma

Projeyi Unity Hub üzerinden **6000.3.11f1** sürümüyle açın. Aşağıdaki sahnelerden herhangi birini seçip **Play** düğmesine basın. Dikey görünüm için Game penceresinde **9:16** oranını seçebilirsiniz. Sahneyi yeniden başlatmak için **R** tuşunu veya sağ üstteki tekrar düğmesini kullanın.

| Sahne dosyası | Kontrol | Video |
|---|---|---|
| [FitTheShape.unity](Assets/Case1_FitTheShape/Scenes/FitTheShape.unity) | İki sütundan birinin en öndeki şekline dokunun. | [Fit the Shape · 0:19](#01-fit-the-shape) |
| [BlockHole.unity](Assets/Case2_BlockHole/Scenes/BlockHole.unity) | Bloğu rengine ve boyutuna uyan deliğe sürükleyip bırakın. | [Block Hole · 0:24](#02-block-hole) |
| [Stickerdom.unity](Assets/Case3_Stickerdom/Scenes/Stickerdom.unity) | Sayfadaki bir çıkartmaya dokunun. | [Stickerdom · 0:32](#03-stickerdom) |
| [Buca.unity](Assets/Case4_Buca/Scenes/Buca.unity) | Diski atmak istediğiniz yönün tersine çekip bırakın. | [Buca · 1:11](#04-buca) |

### Oynanış ve tasarım kararları

Aşağıdaki zamanlar her videonun kendi başlangıcına göredir. Temas ve hareket seslerini karşılaştırmak için videoları sesli izlemenizi öneririm.

#### 01. Fit the Shape

**0:01–0:03 · Şeklin yuvaya oturması.** Beyaz çerçeve, dönen çarkın hangi sırasının aktif olduğunu gösteriyor. Şekil uygun yuvaya kendiliğinden gidiyor. Oturduğu anda hareket kısa süreliğine yavaşlıyor ve temas noktasından komşu küplere doğru bir dalga yayılıyor.

**0:04–0:08 · Trambolinde bekleme.** Aktif sırada yer bulamayan şekiller trambolinde bekliyor. Yeni sıra açıldığında yay önce sıkışıyor, ardından şekli fırlatıyor. Bu kısa hazırlık hareketi, bakışı sıradaki şekle yönlendiriyor.

https://github.com/user-attachments/assets/20a4de52-b99f-4c2b-96aa-f7c522ef01f6

#### 02. Block Hole

**0:02–0:04 · Pembe bloğun kırılması.** Blok hedefin üzerinde kısa bir an asılı kalıyor, ardından hızlanarak düşüyor. Kırılma anında kısa bir duraklama ve kamera sarsıntısı darbeyi vurguluyor. Parçalar deliğe çekilirken izleyici bloğun nereye gittiğini takip edebiliyor.

https://github.com/user-attachments/assets/ab7bb2d0-1ca5-4f12-a985-a368c6a1e32a

#### 03. Stickerdom

**0:02–0:06 · Soyulma ve yapışma.** Çıkartmanın önce köşesi kalkıyor. Kıvrım yüzey boyunca ilerlerken gölgesi kâğıdın sayfadan ne kadar ayrıldığını gösteriyor. Çıkartma üstteki karta ulaştığında kıvrım açılıyor ve gölge daralıyor.

İlk temasta kısa bir kâğıt sesi duyuluyor. Kart tamamlandığında resim piksellere ayrılıyor ve yükselen notalar çalıyor. Böylece yapışma anı ile kartı tamamlama ödülü birbirinden ayrılıyor.

https://github.com/user-attachments/assets/aa366b07-189b-4671-ab6f-d2f42cef2047

#### 04. Buca

**0:02–0:04 · Zincirleme çarpışma.** Diskin çarptığı bloklar savruluyor ve birbirlerine çarptıkça renk değiştiriyor. Yeşil kalan bloklar, deliğin açılması için hangi hedeflere hâlâ temas edilmesi gerektiğini gösteriyor.

**0:04–0:07 · Deliğe giriş.** Kayma sesinin tonu ve seviyesi diskin hızıyla değişiyor. Disk deliğin kenarında dönerek alçalırken izi kısalıyor. Kamera son anda deliğe yaklaşarak bir sonraki atışa geçişi hazırlıyor.

https://github.com/user-attachments/assets/8f6a03ff-bbc5-4e85-a3b1-95ea76850772

### Proje yapısı

Dört sahne tek Unity projesinde bağımsız olarak çalışıyor. Her sahnenin kodu, materyalleri, sesleri ve efektleri kendi `Assets/CaseN_*` klasöründe bulunuyor. [Ortak kod](Assets/Common/Scripts) kamera tepkisi, darbe anında zamanı kısa süreliğine yavaşlatma ve sahneyi yeniden başlatma işlevlerini içeriyor.

Görsel varlıklar için [ROQ başlangıç projesinden](https://github.com/abayir41/roqgamescaserepo) yararlandım. Sahne yerleşimini, kamera açılarını ve ışığı her etkileşim için ayrı düzenledim.

### Geliştirme süreci ve yapay zekâ kullanımı

- **Kod** — Dört oyunun oynanış kodunun büyük çoğunluğunu Claude yazdı. Kod inceleme, yeniden düzenleme ve Unity testlerinde Codex de kullanıldı.
- **Görseller** — Görsel üretim ve iyileştirme sürecinde GPT-6.3 Astra kullanıldı.
- **Ses** — Ses tasarımında yerel dil modellerinden, Stable Audio Open 1.0 ile yerelde üretilen efektlerden ve hazır ses kayıtlarından yararlandım. Bazı efektleri de dalga biçimleri ve filtrelenmiş gürültüyle sentezledim.

Ses kaynakları ve lisans notları her sahnenin kendi klasöründe yer alıyor. [Fit the Shape](Assets/Case1_FitTheShape/Audio/LICENSES.md) · [Block Hole](Assets/Case2_BlockHole/Audio/LICENSES.md) · [Stickerdom](Assets/Case3_Stickerdom/Audio/LICENSES.md) · [Buca](Assets/Case4_Buca/Audio/LICENSES.md)

### Bir sonraki iyileştirme

En iyi sonuca ulaşmak için biraz daha çalışmak istediğim alan **ses tasarımı**. Özellikle Stickerdom'da kâğıt sesinin ödül notaları altında kaybolmaması, Buca'da ise kayma sesinin darbeleri bastırmaması önemli. Bir sonraki adım, dört sahnenin ses seviyelerini telefon hoparlöründe ve kulaklıkta karşılaştırmak, ardından üst üste gelen efektlerin seviyelerini ve zamanlamasını ayarlamak.

---

## English

[↑ Türkçe](#türkçe)

For this ROQ Games case study, I focused on four short interactions. A shape snapping into place, a block breaking apart, a sticker peeling off a page and a puck dropping into a hole each call for a different sense of weight and contact. I tuned the timing, camera movement and sound around the key moment in each scene.

### Running the project

Open the project in Unity Hub with **Unity 6000.3.11f1**. Open any scene below and press **Play**. For a portrait view, select **9:16** in the Game window. Press **R** or use the replay button in the upper-right corner to restart the scene.

| Scene file | Controls | Video |
|---|---|---|
| [FitTheShape.unity](Assets/Case1_FitTheShape/Scenes/FitTheShape.unity) | Tap the front shape in either column. | [Fit the Shape · 0:19](#en-fit-the-shape) |
| [BlockHole.unity](Assets/Case2_BlockHole/Scenes/BlockHole.unity) | Drag a block over the hole that matches its color and size, then release. | [Block Hole · 0:24](#en-block-hole) |
| [Stickerdom.unity](Assets/Case3_Stickerdom/Scenes/Stickerdom.unity) | Tap a sticker on the page. | [Stickerdom · 0:32](#en-stickerdom) |
| [Buca.unity](Assets/Case4_Buca/Scenes/Buca.unity) | Pull back in the opposite direction of your shot and release. | [Buca · 1:11](#en-buca) |

### Gameplay and design decisions

Timestamps are relative to the start of each video. Turn on sound to hear how the audio changes between movement and contact.

<a name="en-fit-the-shape"></a>

#### 01. Fit the Shape

**0:01–0:03 · Snapping into place.** A white frame marks the active row on the rotating drum. The shape moves automatically toward its matching slot. As it settles, the action slows briefly and a ripple spreads from the point of contact to the neighboring cubes.

**0:04–0:08 · Waiting on the trampoline.** If the active row has no matching slot, the shape waits on a trampoline. When the next row opens, the spring compresses before launching the shape. That brief movement draws the eye to the shape about to take off.

https://github.com/user-attachments/assets/20a4de52-b99f-4c2b-96aa-f7c522ef01f6

<a name="en-block-hole"></a>

#### 02. Block Hole

**0:02–0:04 · Breaking the pink block.** The block hangs over the target for a moment, then accelerates downward. A brief pause and a camera shake emphasize the impact as it breaks apart. The fragments trace the block’s path into the hole.

https://github.com/user-attachments/assets/ab7bb2d0-1ca5-4f12-a985-a368c6a1e32a

<a name="en-stickerdom"></a>

#### 03. Stickerdom

**0:02–0:06 · Peeling and sticking.** One corner lifts first. As the curl travels across the sticker, its shadow shows how far the paper has lifted from the page. The sticker flattens and the shadow narrows as it lands on the card above.

A short paper sound marks first contact. When the card is complete, the picture breaks into pixels and a rising series of notes plays. These two cues let the player hear when the sticker lands and when the card is complete.

https://github.com/user-attachments/assets/aa366b07-189b-4671-ab6f-d2f42cef2047

<a name="en-buca"></a>

#### 04. Buca

**0:02–0:04 · Chain reaction.** The puck scatters the blocks. Each block changes color when the puck or another struck block hits it. The remaining green blocks show which targets still need a hit before the hole opens.

**0:04–0:07 · Dropping into the hole.** The pitch and volume of the sliding sound follow the puck’s speed. Its trail shortens as it circles the rim and sinks. The camera moves into the hole just before the next shot begins.

https://github.com/user-attachments/assets/8f6a03ff-bbc5-4e85-a3b1-95ea76850772

### Project structure

All four scenes run independently in one Unity project. Each scene keeps its scripts, materials, audio and effects in its own `Assets/CaseN_*` folder. [Shared scripts](Assets/Common/Scripts) handle camera feedback, brief slowdowns on impact and scene replay.

I used visual assets from the [ROQ starter project](https://github.com/abayir41/roqgamescaserepo) and set up the layout, camera angles and lighting for each interaction.

### Development process and AI use

- **Code** — Claude wrote most of the gameplay code across the four scenes. I also used Codex for code review, refactoring and testing in Unity.
- **Visuals** — I used GPT-6.3 Astra to create and refine visuals.
- **Audio** — I used local language models, effects generated locally with Stable Audio Open 1.0 and prerecorded sounds. I also synthesized some effects from waveforms and filtered noise.

Audio sources and license notes are available for [Fit the Shape](Assets/Case1_FitTheShape/Audio/LICENSES.md), [Block Hole](Assets/Case2_BlockHole/Audio/LICENSES.md), [Stickerdom](Assets/Case3_Stickerdom/Audio/LICENSES.md) and [Buca](Assets/Case4_Buca/Audio/LICENSES.md).

### Next improvement

I’d like to spend more time on **sound design**. In Stickerdom, the paper should remain audible under the reward notes. In Buca, impacts should come through clearly over the sliding sound. My next step is to compare all four scenes on phone speakers and headphones, then adjust the levels and timing of overlapping effects.

[↑ Türkçe](#türkçe) · [↑ English](#english)

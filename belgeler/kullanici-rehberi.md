# Sarnıç kullanıcı rehberi

Sarnıç; dosya adlarında, belgelerin içinde ve videolardaki konuşmalarda tek kutudan arama yapar.

Bu sayfa kısa bir başlangıçtır. Bütün tuşlar ve pencereler programın içindeki yardımda anlatılır: Sarnıç açıkken **F1** tuşuna basın.

## Başlamak

1. Sarnıç'ı açın. İlk açılışta kurulum penceresi çıkarsa derslerin ve belgelerin durduğu klasörü seçin, dizin adımını bilmiyorsanız olduğu gibi bırakın.
2. Üstteki **Ara** kutusuna yazın. Siz yazarken arar.
3. Bir sonuca tıklayın, sağda önizlenir. Çift tıklayın, açılır.

## Ne nerede

| Yapmak istediğiniz | Nasıl |
|---|---|
| Yalnız belgelerde ya da videolarda aramak | Üstteki sekmeler ya da `Ctrl+1` … `Ctrl+4` |
| Videoda bir cümlenin söylendiği ana gitmek | Videoyu açın, sağdaki listede cümleye tıklayın |
| Belgeyi değiştirmek | Belge penceresinde **Düzenle**; sorulunca **Evet** derseniz kopya açılır, özgün dosya değişmez |
| Yeni bir video ya da belgeyi aranabilir yapmak | Sol şeritte **Atölye Yönetimi**, dosyayı seçin, **Kuyruğa ekle** |
| Açık ya da koyu tema, kök klasör | Sol şeritte dişli ya da `Ctrl+,` |
| Yeni sürüme geçmek | Altta "Güncelleme var" yazınca tıklayın |

## Aramayı daraltmak

Bunları Ara kutusuna yazabilir ve yan yana kullanabilirsiniz.

| Yazım | Ne bulur | Örnek |
|---|---|---|
| `"ifade"` | Sözcük öbeğini olduğu gibi | `"yıllık rapor"` |
| `a\|b` | İkisinden birini | `rapor\|tutanak` |
| `!a` | İçinde geçmeyenleri | `rapor !taslak` |
| `*.pdf` | Ada göre joker | `2025*.pdf` |
| `uz:` | Uzantı | `uz:pdf;docx` |
| `tur:` | Dosya türü | `tur:belge` |
| `boyut:` | Boyut | `boyut:>10mb` |
| `tarih:` | Değişiklik tarihi | `tarih:2026-10` |
| `yol:` | Klasör yolu | `yol:arsiv` |
| `icerik:` | Yalnız belge içeriği | `icerik:bütçe` |
| `ders:` / `!ders:` | Yalnız bir derse bağlı / bağlı olmayan dosyalar | `ders: uz:pdf` |

## Sorun olursa

Programı kuran kişiye şunları iletin:

- ekrandaki iletinin metni (ileti açıkken `Ctrl+C` kopyalar)
- Ayarlar penceresindeki **Tanı paketi…** düğmesiyle kaydettiğiniz zip dosyası; içindekileri kaydetmeden önce görürsünüz

Atölye'yi doğrudan kullananlar için ayrıntılar paketteki `KULLANIM.txt` dosyasındadır.

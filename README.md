# BankLite API

Hesap açma, para transferi, vadeli hesap ve bildirim özellikleri olan bir internet bankacılığı API'si. ASP.NET Core 8 ve SQL Server ile yazıldı. Arayüzü: [banklite-client](https://github.com/Yagmurerol/banklite-client).

> Bu bir eğitim projesidir, gerçek bir banka değildir. Gerçek para veya gerçek müşteri bilgisiyle kullanmayın. Yayına almadan önce [Sınırlar](#sınırlar) bölümünü okuyun.

## Özellikler

- Kayıt, giriş, şifre değiştirme, tüm cihazlardan çıkış
- Doğrulama uygulamasıyla (Google veya Microsoft Authenticator) iki adımlı doğrulama
- TRY, USD, EUR ve GBP hesapları; geçerli TR IBAN üretimi
- İki adımlı transfer: önce başlatılır, para ancak onayda aktarılır
- Dekont, kayıtlı alıcılar, bildirimler, vadeli hesap

## Güvenlik

| Risk | Alınan önlem | Kod |
|---|---|---|
| Başkasının hesabına erişim | Kullanıcı kimliği yalnızca oturumdan okunur; başkasının kaydı "bulunamadı" döner. Oturum istemeyen uçlar tek tek işaretlenir, unutulan uç kapalı kalır | `Controllers/ApiController.cs`, `Program.cs` |
| Oturumun çalınması | Token `HttpOnly`, `Secure`, `SameSite=Strict` çerezde durur; JavaScript okuyamaz | `AuthController.cs` |
| Eski oturumun kullanılması | Çıkışta, şifre değişince ve 2FA açılıp kapanınca bütün eski oturumlar geçersiz olur | `AuthService.cs` |
| Şifre deneme | 5 hatalı denemede 15 dakika kilit, IP başına dakikada 10 giriş isteği, var olmayan kullanıcıda da aynı işlem süresi | `AuthService.cs`, `Program.cs` |
| Zayıf veya sızmış şifre | En az 10 karakter ve karmaşıklık kuralı, yaygın şifre listesi, son 5 şifre yasak, BCrypt | `PasswordValidator.cs`, `PasswordService.cs` |
| Yetkisiz transfer | Günlük toplam 5.000 TRY'ye ulaşınca (dövizde 100) tek kullanımlık kod istenir. 5 hatalı kodda transfer iptal olur | `TransferService.cs`, `TotpService.cs` |
| Aynı paranın iki kez harcanması | Bakiye kontrolü ve düşme tek SQL komutudur, transfer bir kez tamamlanır, veritabanı eksi bakiyeyi reddeder | `AccountService.cs`, `BankLiteDbContext.cs` |
| Çift gönderim | `X-Idempotency-Key` ile aynı istek ikinci transferi oluşturmaz | `TransferService.cs` |
| Sahte siteden istek (CSRF) | `SameSite=Strict` çerez ve `Origin` kontrolü | `CookieOriginMiddleware.cs` |
| SQL enjeksiyonu | Bütün sorgular Entity Framework ile parametreli | `services/` |
| Bilgi sızması | Beklenmeyen hatalarda yalnızca izleme numarası döner; yanıtlar önbelleğe alınmaz | `GlobalExceptionHandler.cs`, `SecurityHeadersMiddleware.cs` |
| Repoda gizli bilgi | JWT anahtarı ve bağlantı bilgisi repoda yok; 2FA anahtarları veritabanında şifreli | `Program.cs`, `TotpService.cs` |

## Çalıştırma

Gerekenler: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) ve SQL Server (Express yeterli).

```bash
git clone https://github.com/Yagmurerol/BankLite.Api.git
cd BankLite.Api
dotnet tool install --global dotnet-ef --version 8.0.11
dotnet ef database update
dotnet run --launch-profile http
```

API `http://localhost:5210` adresinde, Swagger `http://localhost:5210/swagger` adresinde açılır. SQL Server farklı bir addaysa bağlantıyı değiştirin:

```bash
dotnet user-secrets set "ConnectionStrings:Default" "Server=.\SQLEXPRESS;Database=BankLiteDb;Trusted_Connection=True;TrustServerCertificate=True"
```

Geliştirmede JWT anahtarı her açılışta kendiliğinden üretilir, bu yüzden API yeniden başlayınca tekrar giriş yapılır. Yeni hesaba başlangıç bakiyesi yazmak yalnızca geliştirmede açıktır.

**Eski veritabanınız varsa** `dotnet ef database update` onu günceller: hatalı üretilmiş IBAN'ların kontrol hanesi düzeltilir, hiç kullanılmamış `LoginAttempts` ve `RevokedTokens` tabloları silinir. Önce yedek alın. Demo verisi önemli değilse yeni bir veritabanı adıyla başlamak daha kolaydır.

## Testler

Testler gerçek SQL Server üzerinde, geçici bir veritabanında çalışır ve her PR'da GitHub'da kendiliğinden koşar.

```bash
dotnet test tests/BankLite.Api.Tests
```

Başlıca senaryolar: başkasının hesabına erişim, eşzamanlı 10 transferde bakiyenin eksiye düşmemesi, aynı onayın iki kez işlenmemesi, hesap kilidi, çalınmış çerezin çıkıştan sonra çalışmaması, 2FA kodunun tekrar kullanılamaması, başka siteden gelen isteğin reddi.

## API

| Yöntem | Adres | İş |
|---|---|---|
| POST | `/api/Auth/register`, `/login`, `/logout`, `/change-password` | Üyelik ve oturum |
| GET, PUT | `/api/Auth/me` | Profil |
| POST | `/api/Auth/2fa/setup`, `/2fa/enable`, `/2fa/disable` | İki adımlı doğrulama |
| GET, POST | `/api/Accounts` | Hesapları listele, hesap aç |
| POST | `/api/Accounts/{id}/close` | Hesap kapat (bakiye 0 olmalı) |
| POST | `/api/Transfers/initiate` | Transfer başlat |
| POST | `/api/Transfers/{id}/confirm` | Transferi onayla |
| GET | `/api/Transfers`, `/api/Transfers/{id}/receipt` | Geçmiş ve dekont |
| GET, POST, DELETE | `/api/Beneficiaries` | Kayıtlı alıcılar |
| GET, POST | `/api/TermDeposits`, `/open`, `/{id}/close` | Vadeli hesap |
| GET, POST, DELETE | `/api/Alerts` | Bildirimler |

## Yayına alma

Ortam değişkenleri:

| Değişken | Açıklama |
|---|---|
| `ConnectionStrings__Default` | SQL Server bağlantısı. Yalnızca gereken yetkiye sahip bir kullanıcıyla, `Encrypt=True` |
| `Jwt__Key` | En az 32 bayt rastgele değer. Örnek üretim: `openssl rand -base64 48` |
| `AllowedHosts` | API'nin alan adı |
| `Cors__AllowedOrigins__0` | Arayüzün adresi |
| `DataProtection__KeysPath` | 2FA anahtarlarını çözen anahtarların klasörü. Kalıcı ve yedekli olmalı; kaybolursa 2FA kullanan kimse giriş yapamaz |

- Arayüz ve API aynı alan adından, HTTPS ile sunulmalı (`/api` yolu API'ye yönlendirilir).
- API bir ters vekil sunucunun arkasındaysa `ForwardedHeaders` ayarlanmalı. Yoksa bütün kullanıcılar tek IP görünür ve giriş sınırı herkese ortak uygulanır.

## Sınırlar

- E-posta veya SMS altyapısı yok: şifremi unuttum ve e-posta doğrulama özelliği yok. Telefonunu kaybeden kullanıcının 2FA'sını yalnızca veritabanı yöneticisi kaldırabilir.
- Hesap kilidi kötüye kullanılabilir: kullanıcı adını bilen biri hesabı 15 dakika kilitleyebilir.
- Transferler yalnızca BankLite hesapları arasındadır.
- Bağımsız bir güvenlik testi (pentest) yapılmadı. Bankacılık mevzuatına (BDDK, KVKK, PCI DSS) uygunluk iddiası yoktur.

Bilerek açık bırakılmış eski sürüm, eğitim amacıyla ayrı duruyor: [BankLite.Api---vulnerable](https://github.com/Yagmurerol/BankLite.Api---vulnerable). `docs/eski-notlar` klasöründeki notlar günceli anlatmaz.

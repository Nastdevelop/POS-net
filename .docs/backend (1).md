# Backend Technical Design --- Restaurant POS

**Stack:** ASP.NET Core Web API · C# · Entity Framework Core ·
PostgreSQL · SignalR\
**Status:** Draft teknis

## 1. Tujuan dan Arsitektur

Backend menyediakan REST API untuk aplikasi Vue, mengelola
autentikasi/otorisasi, order, pembayaran, struk, kas, laporan, audit,
dan event real-time.

Mulai dengan **modular monolith**, bukan microservices. Pisahkan
tanggung jawab per modul agar mudah diuji dan dikembangkan.

## 2. Struktur Project

``` text
backend/
  src/
    Pos.Api/
      Controllers/
      Hubs/
      Middleware/
      Program.cs
      appsettings.json
    Pos.Application/
      Auth/
      Menus/
      Categories/
      Tables/
      Orders/
      Payments/
      Receipts/
      CashTransactions/
      Reports/
      AuditLogs/
      Common/
    Pos.Domain/
      Entities/
      Enums/
      ValueObjects/
      Rules/
    Pos.Infrastructure/
      Persistence/
        PosDbContext.cs
        Configurations/
        Migrations/
      Payments/
      Authentication/
  tests/
    Pos.UnitTests/
    Pos.IntegrationTests/
```

-   `Pos.Api`: HTTP endpoint, middleware, dependency injection, SignalR.
-   `Pos.Application`: use case dan orkestrasi.
-   `Pos.Domain`: entity, enum, aturan bisnis.
-   `Pos.Infrastructure`: EF Core, PostgreSQL, payment provider,
    implementasi teknis.

Controller tidak menjadi tempat seluruh business logic.

## 3. Konfigurasi dan Environment

Simpan konfigurasi sensitif dalam environment variables atau user
secrets saat development. Jangan commit secret ke Git.

Contoh `appsettings.json` (tanpa secret):

``` json
{
  "ConnectionStrings": {
    "DefaultConnection": ""
  },
  "Frontend": {
    "BaseUrl": "http://localhost:5173"
  },
  "Payment": {
    "Provider": "Midtrans",
    "IsProduction": false
  }
}
```

Contoh environment:

``` env
ConnectionStrings__DefaultConnection=Host=localhost;Port=5432;Database=restaurant_pos;Username=postgres;Password=...
Jwt__Issuer=restaurant-pos
Jwt__Audience=restaurant-pos-client
Jwt__Secret=...
Payment__ServerKey=...
Payment__ClientKey=...
```

Gunakan secret manager/environment deployment untuk production. Jangan
mengirim server key gateway ke frontend.

## 4. Database Design

Gunakan UUID untuk primary key dan `numeric/decimal` untuk nominal uang.
Seluruh tabel memiliki `created_at`; tabel yang dapat diubah juga
memiliki `updated_at`.

### `users`

`id`, `name`, `email` unique, `password_hash`, `role` (`Manager`,
`Cashier`), `is_active`, `created_at`, `updated_at`.

### `categories`

`id`, `name`, `description` nullable, `is_active`, `created_at`,
`updated_at`.

### `menus`

`id`, `category_id` FK, `name`, `description` nullable, `price` numeric,
`image_url` nullable, `is_available`, `created_at`, `updated_at`.

### `dining_tables`

`id`, `table_number` unique, `qr_token` unique/random, `is_active`,
`created_at`, `updated_at`.

QR menggunakan token acak yang tidak dapat ditebak, bukan ID database
mentah.

### `orders`

`id`, `order_number` unique, `order_type` (`DineIn`, `Takeaway`),
`table_id` nullable FK, `source` (`QrCustomer`, `CashierManual`),
`customer_access_token_hash` nullable, `order_status`, `subtotal`,
`discount_total` default 0, `grand_total`, `created_by_user_id` nullable
FK, `created_at`, `updated_at`.

### `order_items`

`id`, `order_id` FK, `menu_id` nullable FK, `menu_name_snapshot`,
`unit_price_snapshot`, `quantity`, `line_total`, `notes` nullable,
`created_at`.

Snapshot menjaga histori saat menu atau harga berubah.

### `payments`

`id`, `order_id` FK, `method` (`Cash`, `PaymentGateway`), `provider`
nullable, `provider_reference` nullable, `amount`, `payment_status`,
`paid_at` nullable, `confirmed_by_user_id` nullable FK, `created_at`,
`updated_at`.

Tambahkan unique constraint untuk referensi transaksi provider. Terapkan
aturan agar satu order tidak memiliki pembayaran sukses ganda yang tidak
disengaja.

### `receipts`

`id`, `order_id` FK, `payment_id` FK unique, `receipt_number` unique,
`issued_at`, `created_at`.

### `cash_transactions`

`id`, `type` (`Income`, `Expense`), `amount`, `description` wajib,
`created_by_user_id` FK, `created_at`, `updated_at`, `voided_at`
nullable, `voided_by_user_id` nullable.

### `order_status_histories`

`id`, `order_id` FK, `from_status`, `to_status`, `changed_by_user_id`
nullable, `created_at`, `note` nullable.

### `audit_logs`

`id`, `actor_user_id` nullable, `action`, `entity_type`, `entity_id`,
`description`/metadata JSONB, `created_at`, `correlation_id` nullable.

### `payment_webhook_events`

`id`, `provider`, `provider_event_id` atau event fingerprint unique,
`payload` JSONB, `received_at`, `processed_at` nullable,
`processing_status`, `error_message` nullable.

Simpan payload webhook dengan mempertimbangkan kebijakan retensi dan
jangan menyimpan data sensitif yang tidak diperlukan.

## 5. Relasi Utama

-   Category 1---N Menu.
-   DiningTable 1---N Order.
-   Order 1---N OrderItem.
-   Order 1---N Payment (secara desain, satu payment sukses aktif untuk
    satu order pada versi awal).
-   Payment 1---0..1 Receipt.
-   Order 1---N OrderStatusHistory.
-   User 1---N CashTransaction.
-   User 1---N AuditLog sebagai actor.

## 6. API Endpoint Awal

Semua endpoint menggunakan prefix `/api/v1`.

### Auth

-   `POST /auth/login`
-   `POST /auth/refresh` (jika memakai refresh token)
-   `POST /auth/logout`

### Customer / Public

-   `GET /public/tables/{qrToken}`
-   `GET /public/menus`
-   `GET /public/categories`
-   `POST /public/orders`
-   `GET /public/orders/{orderId}` dengan token akses yang sah
-   `POST /public/orders/{orderId}/payments`
-   `GET /public/orders/{orderId}/receipt`

### Manager

-   `GET/POST /manager/menus`
-   `GET/PUT/DELETE /manager/menus/{id}` (nonaktifkan/soft delete lebih
    disarankan)
-   `GET/POST /manager/categories`
-   `GET/PUT/DELETE /manager/categories/{id}`
-   `GET/POST /manager/tables`
-   `GET/PUT /manager/tables/{id}`
-   `POST /manager/tables/{id}/regenerate-qr`
-   `GET/POST /manager/cashiers`
-   `GET/PUT /manager/cashiers/{id}`
-   `GET /manager/reports/sales`
-   `GET /manager/reports/cash`
-   `GET /manager/audit-logs`

### Cashier

-   `GET /cashier/orders`
-   `GET /cashier/orders/{id}`
-   `POST /cashier/orders`
-   `POST /cashier/orders/{id}/confirm-cash`
-   `PATCH /cashier/orders/{id}/status`
-   `GET /cashier/transactions`
-   `POST /cashier/cash-transactions`
-   `GET /cashier/cash-transactions`

### Payment webhook

-   `POST /webhooks/payments/{provider}`

Endpoint dan payload final disesuaikan dengan provider yang dipilih.
Jangan menerima status pembayaran sukses dari frontend sebagai otoritas.

## 7. Alur Transaksi dan Konsistensi

### Cash

1.  Backend membuat order dan payment Pending.
2.  Cashier menerima uang.
3.  Cashier memanggil endpoint konfirmasi Cash.
4.  Backend memvalidasi role, nominal, status, dan idempotency.
5.  Dalam database transaction: payment Paid, `paid_at`, order Cooking,
    status history, receipt, audit log.
6.  Setelah commit, kirim event SignalR.

### Payment Gateway

1.  Backend membuat order dan payment Pending.
2.  Backend meminta transaksi ke provider dan menyimpan reference.
3.  Provider mengirim webhook.
4.  Backend memverifikasi signature/token provider dan mencocokkan
    reference, nominal, mata uang, serta status.
5.  Proses event secara idempotent. Dalam database transaction: payment
    Paid, order Cooking, receipt, histories, audit.
6.  Setelah commit, kirim event SignalR.

Gunakan idempotency key untuk operasi sensitif. Jangan menahan database
transaction terbuka selama request jaringan ke payment provider.

## 8. Status dan Validasi

-   Payment: `Pending`, `Paid`, `Failed`, `Expired`, `Refunded`.
-   Order: `Pending`, `Cooking`, `Ready`, `Completed`, `Cancelled`.
-   Order masuk `Cooking` hanya setelah payment `Paid`.
-   Cashier hanya boleh melakukan transisi yang diizinkan.
-   Validasi harga, ketersediaan menu, kuantitas, meja aktif, dan total
    dilakukan backend.
-   Gunakan concurrency control/row version atau conditional update
    untuk mencegah dua proses mengubah order secara bersamaan.

## 9. Authentication dan Authorization

-   Password di-hash dengan algoritma aman melalui ASP.NET Core Identity
    atau mekanisme setara.
-   Gunakan JWT access token dengan masa berlaku terbatas; refresh token
    disimpan dan dicabut secara aman bila digunakan.
-   Role policy: `Manager`, `Cashier`.
-   Customer anonim memakai QR token meja dan token akses order acak.
-   Periksa authorization di setiap endpoint. Route guard frontend bukan
    pengamanan.
-   Terapkan rate limit pada login, public order, dan endpoint sensitif.

## 10. SignalR

Hub dapat mengirim notifikasi: - Order baru masuk ke dashboard
cashier. - Payment berubah menjadi Paid/Failed. - Status order
berubah. - Order Ready.

Gunakan group/authorization yang sesuai. Jangan menyiarkan data customer
atau transaksi ke semua koneksi tanpa pembatasan. REST API tetap menjadi
sumber data utama; SignalR hanya kanal notifikasi.

## 11. Timestamp dan Audit

-   Simpan timestamp server dalam UTC (`timestamp with time zone` di
    PostgreSQL).
-   UI mengubah tampilan ke `Asia/Jakarta`.
-   Gunakan `created_at`, `updated_at`, `paid_at`, `issued_at`, dan
    histori status sesuai kebutuhan.
-   Audit log append-only dari aplikasi; cashier tidak dapat mengedit
    atau menghapusnya.
-   Catat actor, aksi, entity, waktu, dan perubahan penting.

## 12. Keamanan dan Operasional

-   Wajib HTTPS di production.
-   CORS dibatasi ke domain frontend.
-   Validasi request dan ukuran payload.
-   Parameterized query/EF Core; jangan merangkai SQL dari input.
-   Secret hanya di server.
-   Log tidak boleh mencetak password, token, atau secret.
-   Backup PostgreSQL terjadwal dan uji pemulihan.
-   Gunakan migration EF Core yang ditinjau sebelum production.
-   Tambahkan health checks dan structured logging.

## 13. Testing

-   Unit test aturan status dan perhitungan order.
-   Integration test endpoint dengan PostgreSQL test database.
-   Test webhook signature, nominal mismatch, event duplikat, dan event
    terlambat.
-   Test konfirmasi Cash ganda.
-   Test authorization setiap role.
-   Test transaksi database untuk penerbitan receipt.
-   Test timestamp dan audit untuk aksi penting.

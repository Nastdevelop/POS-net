# Restaurant POS — Backend

Implementasi backend **Restaurant POS** (ASP.NET Core Web API + EF Core + PostgreSQL + SignalR) sesuai `.docs/prd (3).md` dan `.docs/backend (1).md`.

## Stack

- .NET 10 / ASP.NET Core Web API (Minimal API)
- Entity Framework Core 10 + PostgreSQL (Npgsql)
- JWT Bearer + BCrypt
- SignalR
- Swagger (development)

## Struktur

```text
Pos.slnx
src/
  Pos.Api/             # endpoint, middleware, SignalR hub, auth wiring
  Pos.Application/     # use case/service, DTO, validasi, audit
  Pos.Domain/          # entity, enum, aturan status
  Pos.Infrastructure/  # EF Core, PostgreSQL, JWT, payment gateway, seeder
tests/
  Pos.UnitTests/
  Pos.IntegrationTests/
```

## Setup

1. Copy environment template:

   ```powershell
   Copy-Item .env.example .env
   ```

   Isi `DATABASE_URL`, `JWT_KEY`, dan kredensial manager. Semua contoh credential ada di `.env.example`. Jangan commit `.env`.

2. Terapkan migration:

   ```powershell
   dotnet ef database update --project src/Pos.Infrastructure --startup-project src/Pos.Api
   ```

3. Jalankan API:

   ```powershell
   dotnet run --project src/Pos.Api --launch-profile http
   ```

   - API: `http://localhost:5080`
   - Swagger: `http://localhost:5080/swagger`
   - Health: `http://localhost:5080/health`

4. Login manager memakai `MANAGER_EMAIL` / `MANAGER_PASSWORD` dari `.env` (fallback `ADMIN_EMAIL` / `ADMIN_PASSWORD`).

`SEED_DEMO_DATA=true` menambahkan kategori, menu, dan 6 meja saat database masih kosong.

## CORS

Origin yang diizinkan (lihat `src/Pos.Api/appsettings.json`):

- `http://localhost:5173`
- `https://pos-modern.vercel.app`

SignalR memakai credentials, jadi origin harus eksplisit (tidak boleh `*`).

## Deploy Vercel (demo)

Vercel tidak punya runtime .NET first-party, tapi **Container Runtime** menjalankan `Dockerfile` di root sebagai Vercel Function. `Dockerfile` sudah disiapkan; tidak perlu `vercel.json` untuk project baru — Vercel mendeteksi container otomatis. Kalau project sudah terdeteksi framework lain:

```powershell
vercel project update --framework container --yes
```

1. Import repo ini sebagai **Vercel project baru** (Framework: Container).
2. Tambah Postgres (Marketplace/eksternal) dan Redis (disarankan Upstash).
3. Set Environment Variables di project:

   | Variable | Nilai demo |
   |---|---|
   | `DATABASE_URL` | pooled Postgres URL. `DATABASE_URL`, bukan `POSTGRES_URL` |
   | `PORT` | opsional; default Vercel 80 sudah didukung image |
   | `JWT_KEY` | random, minimal 32 karakter |
   | `MANAGER_EMAIL` / `MANAGER_PASSWORD` | kredensial manager demo |
   | `PAYMENT_WEBHOOK_SECRET` | random; wajib karena image berjalan sebagai `Production` |
   | `PAYMENT_PROVIDER` | `Simulated` |
   | `SEED_DEMO_DATA` | `true` — isi kategori/menu/6 meja saat database kosong |
   | `APPLY_MIGRATIONS` | `true` — migration + seed dilindungi advisory lock Postgres |
   | `ENABLE_SWAGGER` | default aktif di demo; set `false` untuk matikan |
   | `REDIS_CONNECTION_STRING` | endpoint TCP Redis: `host:port,password=...,ssl=true` |

   `REDIS_CONNECTION_STRING` memakai format StackExchange.Redis. REST URL/token dari Upstash tidak cukup — ambil Redis URL/TCP endpoint dari dashboard.

4. Deploy, lalu tes `https://<app>.vercel.app/health` dan `/swagger`.
5. Frontend `https://pos-modern.vercel.app`: set `VITE_API_URL=https://<app>.vercel.app`.

Alternatif migrasi lewat CLI (tanpa `APPLY_MIGRATIONS`):

```powershell
vercel env pull .env.local
dotnet ef database update --project src/Pos.Infrastructure --startup-project src/Pos.Api
```

Catatan Vercel:

- Container Runtime masih Beta. Image di-build Vercel, tidak butuh Docker lokal.
- Function scale-to-zero setelah 5 menit di Production (30 detik di Preview). Request pertama cold. Websocket cashier aktif menahan instance tetap hidup.
- WebSocket didukung, tapi putus di max duration (Hobby 300s). Client SignalR auto-reconnect; `PosHub.OnConnectedAsync` mengulang join group `cashier`.
- Tanpa `REDIS_CONNECTION_STRING`, broadcast mulai dari instance berbeda tidak sampai ke cashier. Set Redis untuk demo multi-instance.
- Migration gagal = startup gagal, bukan API dengan database kosong. Advisory lock mencegah dua instance migrate/seed bersamaan.
- TLS ditangani edge; `UseHttpsRedirection` hanya aktif di Development.
- Limit body/response 4.5 MB — cukup untuk endpoint POS ini.
- CORS tetap dua origin. Preview selain `https://pos-modern.vercel.app` ditolak; tambahkan via `Frontend:AllowedOrigins` kalau perlu.

## Endpoint utama

Semua endpoint di bawah prefix `/api/v1`.

| Area | Endpoint |
|---|---|
| Auth | `POST /auth/login`, `GET /auth/me` |
| Public | `GET /public/tables/{qrToken}`, `GET /public/categories`, `GET /public/menus` |
| Public order | `POST /public/orders`, `GET /public/orders/{id}`, `POST /public/orders/{id}/payments`, `GET /public/orders/{id}/receipt` |
| Cashier | `GET/POST /cashier/orders`, `POST /cashier/orders/{id}/confirm-cash`, `PATCH /cashier/orders/{id}/status` |
| Cashier receipt | `GET /cashier/orders/{id}/receipt`, `POST /cashier/orders/{id}/receipt/reprint` |
| Cashier cash book | `GET/POST /cashier/cash-transactions`, `GET /cashier/transactions`, `POST /cashier/cash-transactions/{id}/void` |
| Manager | CRUD `/manager/categories`, `/manager/menus`, `/manager/tables`, `/manager/cashiers` |
| Manager reports | `GET /manager/reports/sales`, `GET /manager/reports/cash`, `GET /manager/audit-logs`, `GET /manager/orders` |
| Webhook | `POST /webhooks/payments/{provider}` |

Customer mengakses order dengan header `X-Order-Token` (token dikembalikan sekali saat order dibuat).

## Aturan pembayaran

- Cash: payment `Pending` sampai cashier memanggil `confirm-cash`.
- Gateway: payment `Paid` hanya dari webhook dengan signature valid.
- Webhook wajib menyertakan `eventId` unik dan `providerReference`. Event duplikat diabaikan (idempotent).
- Signature: HMAC-SHA256 body mentah dengan `PAYMENT_WEBHOOK_SECRET`, dikirim di header `X-Webhook-Signature` (format `sha256=<hex>`).
- Setelah `Paid`: order menjadi `Cooking`, status history dan receipt dibuat dalam satu `SaveChanges` (satu transaksi database).
- Provider default: `Simulated` sampai Midtrans/Xendit dipilih.

Contoh payload webhook ada di `Pos.http`.

## Testing

```powershell
dotnet build Pos.slnx
dotnet test Pos.slnx
```

- `Pos.UnitTests`: aturan transisi status, token akses order, dan penomoran dokumen.
- `Pos.IntegrationTests`: API dijalankan in-process dengan EF Core InMemory, jadi tidak perlu PostgreSQL. Test mencakup login/RBAC, order QR, pembayaran cash, transisi status, struk, verifikasi HMAC webhook, nominal tidak cocok, dan event duplikat.

## Catatan / belum diimplementasikan

- Refresh token/logout, rate limiting.
- Optimistic concurrency/row version untuk update order bersamaan.
- Refund/cancel setelah pembayaran (saat ini ditolak).
- Integrasi provider gateway nyata (Midtrans/Xendit).
- Shift kas, modal awal, tutup kas, rekonsiliasi.
- Multi-cabang, printer thermal.
- Konversi zona waktu ditampilkan di frontend; API menyimpan/mengembalikan UTC.

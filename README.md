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

## Deploy Render (demo)

`render.yaml` menyiapkan semuanya: web service Docker, Render Postgres, dan Render Key Value (Redis) di region `singapore`.

1. Render Dashboard → **New → Blueprint** → connect repo GitHub `POS-net` → pilih branch `main` → **Apply**.
2. Render akan meminta `MANAGER_EMAIL` dan `MANAGER_PASSWORD` (`sync: false`). `JWT_KEY` dan `PAYMENT_WEBHOOK_SECRET` dibuat otomatis (`generateValue`).
3. Deploy selesai, tes `https://restaurant-pos-api.onrender.com/health` dan `/swagger`.
4. Frontend `https://pos-modern.vercel.app`: set `VITE_API_URL=https://restaurant-pos-api.onrender.com`.

Variabel utama dari Blueprint:

| Variable | Sumber |
|---|---|
| `DATABASE_URL` | otomatis dari `restaurant-pos-db` |
| `REDIS_URL` | otomatis dari `restaurant-pos-redis`; `redis://` dinormalisasi aplikasi |
| `PORT` | Render inject `10000`; aplikasi bind ke sana |
| `JWT_KEY` / `PAYMENT_WEBHOOK_SECRET` | generated, jangan hardcoded |
| `MANAGER_EMAIL` / `MANAGER_PASSWORD` | diisi saat apply Blueprint |
| `PAYMENT_PROVIDER` | `Simulated` |
| `SEED_DEMO_DATA` / `APPLY_MIGRATIONS` | `true` — isi data demo + migration saat start |
| `ENABLE_SWAGGER` | `true` — default aktif di demo |

Validasi Blueprint lokal (opsional, butuh Render CLI ≥2.7):

```powershell
render blueprints validate render.yaml
```

Migrasi manual tanpa `APPLY_MIGRATIONS`:

```powershell
dotnet ef database update --project src/Pos.Infrastructure --startup-project src/Pos.Api
```

Catatan Render:

- Free web service mati setelah 15 menit tanpa traffic (HTTP/WebSocket). Request pertama butuh ±1 menit untuk bangun. Websocket cashier aktif menahan service tetap hidup.
- Free Postgres: 1 GB, kadaluarsa 30 hari setelah dibuat, tanpa backup dan connection pooling. Upgrade ke paid untuk demo jangka panjang.
- WebSocket didukung native. Redis backplane aktif lewat `REDIS_URL` supaya broadcast antar instance sampai.
- Migration gagal = startup gagal, bukan API dengan database kosong. Advisory lock mencegah migrate/seed ganda.
- TLS diterminasi load balancer; `UseHttpsRedirection` hanya aktif di Development.
- CORS tetap dua origin. Frontend Vercel preview selain `https://pos-modern.vercel.app` ditolak; tambahkan via `Frontend:AllowedOrigins` kalau perlu.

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

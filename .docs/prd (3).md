# PRD --- Restaurant POS

**Versi:** 1.0 · **Status:** Draft kebutuhan produk

## 1. Ringkasan

Aplikasi POS restoran dengan tiga role: Manager, Cashier, dan Customer.
Customer dapat memesan sendiri melalui QR Code di meja. Cashier juga
dapat memasukkan pesanan secara manual. Pembayaran mendukung Cash dan
Payment Gateway. Setelah pembayaran terkonfirmasi, sistem menerbitkan
struk. Cashier mengelola status pesanan; sistem tidak menggunakan
Kitchen Display System (KDS).

## 2. Tujuan

-   Mempermudah pemesanan dine-in melalui QR Code.
-   Menyediakan input pesanan manual oleh cashier untuk customer yang
    tidak scan QR.
-   Menyatukan alur order, pembayaran, struk, dan laporan.
-   Mencatat kas masuk/keluar dan aktivitas pengguna secara dapat
    ditelusuri.

## 3. Role dan Hak Akses

### Customer

-   Membuka menu melalui QR Code meja tanpa registrasi.
-   Melihat kategori, menu, harga, dan ketersediaan.
-   Mengelola keranjang dan mengirim pesanan.
-   Memilih Cash atau Payment Gateway.
-   Melihat status order dan struk setelah pembayaran berhasil.

### Cashier

-   Login ke dashboard cashier.
-   Melihat pesanan QR dan manual.
-   Membuat pesanan manual Dine-in atau Takeaway.
-   Memilih meja untuk Dine-in.
-   Mengonfirmasi pembayaran Cash.
-   Melihat status pembayaran Payment Gateway.
-   Mengubah status order: Cooking, Ready, Completed.
-   Mencatat kas masuk dan kas keluar dengan keterangan wajib.
-   Melihat detail transaksi dan mencetak ulang struk.

### Manager

-   Login ke dashboard manager.
-   Melihat dashboard dan laporan penjualan/kas.
-   CRUD kategori dan menu.
-   Mengelola meja dan QR Code.
-   Mengelola akun Cashier.
-   Melihat transaksi dan audit log.

## 4. Fitur dan Alur Utama

### 4.1 QR Dine-in

1.  Customer scan QR unik pada meja.
2.  Halaman menu menampilkan nomor meja yang tervalidasi backend.
3.  Customer memilih menu, kuantitas, dan mengirim order.
4.  Sistem menyimpan order dan item dengan snapshot nama serta harga.
5.  Customer memilih metode pembayaran.
6.  Customer dapat memantau status order dan membuka struk setelah
    pembayaran berhasil.

### 4.2 Input Manual Cashier

1.  Cashier memilih Dine-in atau Takeaway.
2.  Jika Dine-in, cashier memilih meja.
3.  Cashier menambahkan menu dan kuantitas.
4.  Backend menghitung total.
5.  Cashier membuat order dan memproses pembayaran sesuai metode yang
    dipilih.
6.  Alur status, pembayaran, struk, dan audit sama dengan order QR.

### 4.3 Pembayaran Cash

-   Order berstatus `Pending` sampai customer membayar kepada cashier.
-   Cashier memverifikasi uang yang diterima lalu mengonfirmasi
    pembayaran.
-   Backend menyimpan petugas dan waktu konfirmasi.
-   Payment menjadi `Paid`, order menjadi `Cooking`, lalu struk
    diterbitkan.

### 4.4 Pembayaran Payment Gateway

-   Backend membuat transaksi pada provider.
-   Customer menyelesaikan pembayaran di halaman/kanal provider.
-   Backend memverifikasi webhook provider.
-   Hanya webhook valid yang boleh menandai payment `Paid`.
-   Setelah valid: payment `Paid`, order `Cooking`, dan struk
    diterbitkan.
-   Redirect browser bukan bukti pembayaran. Webhook berulang harus aman
    diproses tanpa duplikasi.

### 4.5 Status

**Payment:** `Pending`, `Paid`, `Failed`, `Expired`, `Refunded`.

**Order:** `Pending`, `Cooking`, `Ready`, `Completed`, `Cancelled`.

-   Order hanya masuk `Cooking` setelah payment `Paid`.
-   Cashier mengubah `Cooking` → `Ready` → `Completed`.
-   Customer tidak boleh mengubah status operasional.
-   Pembatalan/refund wajib mengikuti aturan dan tercatat.

### 4.6 Struk

-   Struk diterbitkan hanya setelah pembayaran terkonfirmasi, baik Cash
    maupun Payment Gateway.
-   Berisi nama usaha, nomor struk/order, tanggal dan waktu, tipe order,
    meja jika dine-in, item, kuantitas, harga, subtotal, total, dan
    metode pembayaran.
-   Customer dapat melihat/mengunduh struk digital.
-   Cashier dapat mencetak atau mencetak ulang; aktivitas cetak ulang
    dicatat.
-   Satu pembayaran sukses menghasilkan satu struk utama.

### 4.7 Kas Masuk/Keluar

Cashier dapat mencatat: - Jenis: Income atau Expense. - Nominal lebih
dari nol. - Keterangan wajib. - Pengguna pembuat dan waktu.

Catatan kas bukan pembayaran order. Koreksi tidak dilakukan dengan
menghapus jejak; gunakan pembatalan/penyesuaian yang tercatat.

### 4.8 Timestamp dan Audit

Semua aksi penting dicatat menggunakan waktu server: order
dibuat/diubah, payment dibuat/dibayar/gagal, konfirmasi Cash, perubahan
status order, struk diterbitkan/dicetak ulang, kas dicatat/dikoreksi,
serta perubahan menu/meja/akun.

Audit menyimpan actor, action, entity type/id, ringkasan perubahan,
timestamp, dan correlation/request ID bila tersedia. Waktu disimpan UTC
dan ditampilkan dalam zona `Asia/Jakarta` (WIB).

## 5. Aturan Bisnis

1.  Backend menghitung ulang harga dan total; jangan percaya total dari
    frontend.
2.  Simpan snapshot nama dan harga menu pada item order.
3.  Webhook harus diverifikasi dan idempotent.
4.  Struk hanya terbit setelah payment `Paid`.
5.  Hanya Cashier berwenang yang dapat mengonfirmasi pembayaran Cash dan
    mengubah status order.
6.  Hak akses harus diperiksa di backend.
7.  Perubahan penting dan koreksi transaksi wajib meninggalkan audit
    trail.
8.  Menu/meja nonaktif tidak dapat digunakan untuk order baru.

## 6. Belum Diputuskan

-   Pesanan tambahan pada meja yang sama: order baru atau digabung.
    Rekomendasi awal: order terpisah.
-   Apakah customer QR boleh memilih Cash lalu membayar di kasir, atau
    Cash hanya dipilih cashier.
-   Provider gateway: Midtrans atau Xendit.
-   Aturan refund/pembatalan setelah dibayar.
-   Modal awal, shift, tutup kas, dan rekonsiliasi kas.
-   Printer thermal dan format kertas.
-   Apakah aplikasi akan mendukung banyak cabang.

## 7. Kriteria Penerimaan

-   QR meja membuka menu meja yang benar.
-   Cashier dapat membuat order manual Dine-in/Takeaway.
-   Cash tetap Pending sampai dikonfirmasi Cashier.
-   Payment Gateway hanya Paid setelah webhook valid.
-   Pembayaran sukses menerbitkan struk yang dapat dilihat customer.
-   Cashier dapat mengelola status Cooking, Ready, Completed.
-   Keterangan kas masuk/keluar wajib.
-   Manager dapat mengelola menu, kategori, meja, Cashier, dan laporan.
-   Aktivitas penting memiliki timestamp dan audit log.
-   Seluruh UI menyediakan Light Mode dan Dark Mode.

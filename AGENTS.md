# AetherJump / LegionKnight

## Aturan update Android

- Saat menguji di Unity Editor, atur `UnityService` singleton ke **`InitCondition = Editor`**. Sebelum build Android, pastikan `InitCondition = Build` pada scene yang dikemas, termasuk salinan scene CCD; verifikasi kembali sebelum build.

- **Build AAB hanya dijalankan ketika pengguna secara eksplisit meminta agen membuat build.** Perubahan kode/aset, audit, atau perbaikan tidak otomatis memicu build. Jika pengguna ingin membangun sendiri, agen hanya menyiapkan kebutuhan build dan tidak menjalankan build AAB.
- Sebelum menyatakan **siap Build** atau menyerahkan tombol Build kepada pengguna, unggah baseline CCD yang sesuai lalu verifikasi semua URL publik katalog, hash, bundle, dan manifest channel dengan ukuran serta SHA-256 yang cocok. Jangan menunda unggahan awal CCD sampai setelah AAB selesai. Bekukan konten yang telah diverifikasi dan tolak build bila konten/katalog/config berubah. Batas ukuran AAB tetap diperiksa pada file hasil build sebenarnya.
- **Setiap file AAB yang dibuat wajib lebih kecil dari 100.000.000 byte (100 MB desimal)**. Batas ukuran ini bukan perintah untuk membuat build setiap ada perubahan.
- Tambahan aset/konten game harus dikemas melalui **Unity Cloud Content Delivery (CCD)**; paket lokal dipertahankan untuk bootstrap dan kebutuhan awal yang minimum.
- **Kualitas gambar wajib dipertahankan.** Jangan menurunkan resolusi atau kualitas impor/kompresi tekstur untuk mengejar batas ukuran.
- Untuk integrasi aset baru, perubahan kemasan konten, dan build/rilis Android, baca dan terapkan skill [aetherjump-android-delivery](<C:/Users/Pongo/Documents/ChatGPT/AetherJump AI/.agents/skills/aetherjump-android-delivery/SKILL.md>).

Periksa ukuran file AAB akhir, bukan angka unduhan Google Play, ukuran instalasi, atau `BuildReport.totalSize`. Pastikan scene/katalog CCD memuat perubahan scene sumber terbaru dan versi konten untuk build lama tetap tersedia.

## Pembersihan setelah build

- Setiap selesai build, verifikasi hasil lalu bersihkan hasil build lama/duplikat, backup build yang sudah tidak diperlukan, dan file sementara yang terbukti aman serta tidak sedang dipakai.
- Tetap simpan build terbaru yang valid beserta simbol debug dan backup yang masih diperlukan. Pertahankan binary baseline dan data CCD/Addressables yang masih dipakai untuk rilis aktif, pemulihan versi, atau pengujian update konten; build baru yang gagal tidak menggantikan build valid terakhir.
- Lindungi aset sumber, scene/prefab, konfigurasi proyek, `.git`, kontrak kompatibilitas, katalog/bundle/content state baseline CCD yang masih dibutuhkan, dan cache yang sedang dipakai. Jangan menghapus release/badge CCD yang masih digunakan build terbit.
- Hapus hanya artefak lokal yang sudah diperiksa kegunaannya dan dipastikan berada dalam folder output/temp yang dituju. Jika statusnya belum jelas, pertahankan file tersebut. Catat ruang yang dibebaskan dan build/baseline yang disimpan, lalu verifikasi file yang dipertahankan tetap utuh. Rincian alur mengikuti skill `aetherjump-android-delivery`.

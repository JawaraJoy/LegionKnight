# Pembaruan konten AetherJump

## Batas dan kompatibilitas

Build AAB hanya dijalankan jika pengguna secara eksplisit memintanya. Perubahan kode/aset atau audit tidak memicu build AAB. Jika pengguna membangun sendiri, siapkan konfigurasi dan baseline konten tanpa menjalankan build player. Setiap AAB yang dibuat tetap harus kurang dari **100.000.000 byte**. Gambar mempertahankan sumber, resolusi, dan kualitas impor; aset baru masuk bundle CCD. Guard build Android menolak AAB yang mencapai atau melebihi batas tersebut.

Loader baru memerlukan satu pembaruan aplikasi awal. Setelah terpasang, aplikasi memeriksa manifest channel sebelum membuka scene game. Manifest menunjuk katalog dan bundle versi immutable; hanya pointer channel yang berpindah ke release kompatibel. Katalog tidak diganti ketika game sedang berjalan.

Setiap keluarga aplikasi memiliki ID kompatibilitas sendiri. Penerbitan memeriksa fingerprint kode runtime, plugin, Unity/paket, define Android, arsitektur, serta tipe konten yang disertakan dalam baseline. Kode/mekanik/tipe baru yang belum tersedia pada aplikasi memerlukan AAB baru. Metadata kompatibilitas disimpan di `ContentDelivery/Editor/Compatibility` dan tidak masuk player.

Grup default Addressables diarahkan ke grup remote `CC`, termasuk bundle shader/builtin dan MonoScript bersama. Dengan demikian, katalog konten baru tidak bergantung pada bundle lokal baru yang belum ada pada AAB pemain. Tipe script yang belum dikompilasi dalam player tetap memerlukan update aplikasi.

## Urutan startup Android

Bootstrap lokal memeriksa Google Play sebelum menginisialisasi Addressables, memeriksa manifest CCD, atau mengunduh bundle. Saat update aplikasi tersedia, alur Immediate yang sudah dipakai proyek tetap diprioritaskan. Batal, gagal, hasil tidak diketahui, serta download/instalasi yang belum selesai tidak membuka akses CCD; pemain dapat Retry. Update flexible yang sudah terunduh diselesaikan lebih dulu dan proses baru sesudah restart akan memeriksa ulang.

Sesudah Google Play menyatakan aplikasi terpasang sudah terkini, checkpoint dalam memori membolehkan CCD menggunakan channel kompatibilitas aplikasi tersebut. Setelah Home dimuat, pemanggil update legacy memakai checkpoint itu untuk meneruskan callback login Play Games yang sama tanpa pemeriksaan Google Play kedua. Checkpoint tidak disimpan lintas peluncuran aplikasi. Retry unduhan CCD dalam sesi yang sama tidak mengulang pemeriksaan aplikasi yang sudah selesai. Di Unity Editor, pemeriksaan Google Play dilewati; untuk tes scene gunakan UnityService.InitCondition = Editor dan kembalikan ke Build sebelum build Android.

## Update gambar atau hero yang kompatibel

1. Integrasikan aset dan konfigurasinya. Untuk hero, perbarui daftar `HeroesCollection` pada scene sumber beserta referensi UI, pool/gacha, deck, dan prefab yang dibutuhkan. Tersedianya sebuah bundle saja tidak otomatis menambahkan hero ke daftar permainan.
2. Pertahankan semua ID hero yang sudah diterbitkan agar data pemain tetap terbaca. Nama tampilan atau gambar boleh diperbarui tanpa mengganti ID hero.
3. Jalankan `CcdUpdateWorkflow.PrepareCompatibleContent("content-YYYYMMDD-rN")` dengan nama versi baru. Ini menyalin scene sumber terbaru ke scene remote dan memastikan `UnityService.InitCondition = Build` pada salinan produksi.
4. Jalankan `ScheduleBuild(version)` dan tunggu `Logs/CCD/live-update-status.txt` menunjukkan `Succeeded`. Hindari menjalankan test runner atau build lain bersamaan.
5. Jika tugas mencakup penerbitan, jalankan `Publish(version)` dan tunggu task selesai. Verifikasi URL `content.json`, katalog, dan bundle. Tidak perlu membangun atau mengunggah AAB untuk update yang kompatibel ini.

API Editor berada di namespace `Rush.Editor.ContentDelivery`. `PrepareCompatibleContent` dan `ScheduleBuild` adalah metode instance. `Publish` mengembalikan `Task<string>`. Sumber helper: `Assets/00_Rush/ContentDelivery/Editor/CcdUpdateWorkflow.cs`.

## Keluarga aplikasi baru

Untuk perubahan kode atau tipe yang memerlukan aplikasi baru, gunakan `PreparePlayer(contentVersion, versionCode)` dengan version code baru. Bangun konten baseline terlebih dahulu. Sebelum menyatakan siap Build, tunggu `await CcdManualDelivery.Shared.Prepare(contentVersion, versionCode)` selesai: helper menerbitkan baseline pada channel keluarga baru lalu memeriksa seluruh URL publik. Helper ini tidak membuat AAB dan tidak mengisi hasil validasi AAB sebelum file benar-benar ada. Pengunggahan ke Play Console dilakukan hanya ketika tugas pengguna mencakup rilis aplikasi.

### Build manual yang sudah dipersiapkan

1. Siapkan keluarga aplikasi dan bangun baseline konten, lalu jalankan dan tunggu task `CcdManualDelivery.Shared.Prepare(contentVersion, versionCode)` sampai selesai. Unity harus tetap terbuka selama unggahan dan verifikasi. Status belum siap sepanjang proses ini.
2. Helper memeriksa ukuran/SHA-256 setiap file publik dan manifest channel. Receipt `prebuild-readiness.json` dan plan aktif baru ditulis setelah semuanya cocok. Konten remote, content state, kandidat, katalog lokal yang tertanam dalam AAB, konfigurasi Addressables dan build profile dibekukan. Kunci keystore boleh diisi setelah persiapan.
3. Setelah status **Ready for user Build**, pengguna memasukkan password keystore dan menekan Build. Pre-build guard menolak plan lama/belum terverifikasi, file/katalog/config yang berubah, atau Addressables yang akan dibangun ulang bersama player.
4. Sesudah build pengguna berhasil, guard memeriksa panjang file AAB sebenarnya harus di bawah 100.000.000 byte, mengembalikan sumber font TMP, dan mencatat receipt `manual-delivery.json`. Publikasi awal CCD sudah selesai sebelumnya. Tidak ada build AAB otomatis.

`Publish` / `ValidateCandidate` untuk update kompatibel tetap mewajibkan baseline AAB yang terukur. API `PublishPreparedPlayerBaseline` hanya untuk baseline tepat dari keluarga aplikasi baru, version code yang sesuai, dan channel baru; tidak dapat digunakan untuk mengganti update kompatibel. Badge versi immutable dipertahankan. Checkpoint publikasi ditulis sebelum verifikasi sehingga kegagalan CDN sementara dapat dicoba lagi tanpa build ulang dan tanpa menerbitkan ulang badge. Bila proses terputus antara penetapan badge immutable dan channel, pemulihan baseline hanya boleh menggunakan release yang sama setelah seluruh file publik cocok; badge immutable tidak dipindahkan.

Jika kode atau aset berubah sesudah persiapan, siapkan dan verifikasi ulang konten sebelum build berikutnya. AAB gagal atau terlalu besar tidak boleh didistribusikan dan tidak menggantikan baseline binary valid sebelumnya. Baseline CCD keluarga baru yang sudah dipublikasikan tetap disimpan; kegagalan build tidak menghapus release atau badge. File build/baseline lama dipertahankan bila kebutuhannya belum dapat dipastikan.

Simpan kontrak kompatibilitas bersama proyek. Jangan menyunting fingerprint, daftar tipe, atau hasil validasi AAB untuk melewati pemeriksaan. Gunakan baseline yang dibekukan ketika membangun ulang player pada keluarga tersebut.

## Fallback dan rollback

- Manifest tidak kompatibel, tidak tersedia, atau rusak: gunakan katalog terakhir yang berhasil, atau katalog baseline.
- Katalog baru harus lolos hash SHA-256, pemeriksaan scene/label, dan unduhan dependensi sebelum diaktifkan.
- Pointer last-good ditulis setelah scene berhasil dibuka. File backup pointer dipertahankan untuk pemulihan penulisan yang terputus.
- Kegagalan pembaruan dapat memakai konten lama yang seluruh bundlenya masih tersimpan; koneksi untuk autentikasi Play Games tetap mengikuti alur login aplikasi.
- Rollback tidak boleh menghilangkan hero yang sudah diterbitkan. Koreksi konten melalui release baru yang mempertahankan ID hero tersebut.
- Jangan menimpa badge versi immutable atau release yang dipakai aplikasi lama. Channel kompatibel sengaja dapat berpindah; badge versi konten tetap menunjuk snapshot yang sama.

Validasi logika tersedia pada `Rush.Tests.ContentUpdateTests`. Uji perangkat Android tetap diperlukan untuk tampilan, login Play Games, dan perilaku hero aktual.

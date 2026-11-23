---
name: aetherjump-create-hero
description: Buat hero AetherJump (Unity LegionKnight) dengan alur Allain, dari blueprint dan portrait sampai rig, kit, deck, teks Simple/Upgrade kartu hero, character selection, gacha, dan uji playable. Gunakan juga untuk satu tahap produksi, perombakan dari blueprint, penyelarasan rarity aset, atau standar tampilan, mekanik, dan effort hero Epic dan Legendary.
---

# Membuat hero AetherJump

Untuk memperbarui ikon skill, indikator status, dan platform hero yang sudah playable, gunakan [alur revamp Kael dan Liura](../aetherjump-revamp-hero/SKILL.md).

Untuk ilustrasi dan revisi visual karakter, terapkan [gaya karakter AetherJump](../aetherjump-art-style/SKILL.md) dengan referensi Allain dan Vesper yang disetujui.

Mulai dari brief terbaru dan aset yang sudah diterima pengguna. Untuk permintaan satu tahap, kerjakan hasil yang diminta, misalnya portrait chibi saja. Untuk permintaan sampai playable, lanjutkan hingga hero dapat dipilih dan dimainkan dari Home. Saat bekerja lewat Unity MCP, periksa nama dan path proyek pada instance yang aktif. Lokasi aset dan titik pendaftarannya ada di [peta proyek LegionKnight](references/legionknight.md).

## Rarity hero dan asetnya

Saat merakit config, gunakan `HeroUnitConfig.CollectibleField.RarityConfig` sebagai acuan untuk semua skill, ability, platform, kartu deck, dan reward gacha khas hero. Terapkan [aturan rarity aset hero](references/rarity-hero.md) pada aset baru maupun duplikat, termasuk efek turunan dan summon.

## Skala produksi hero Epic dan Legendary

Mulai dari rarity yang dipilih pengguna. Saat menyusun blueprint atau merevisi art dan kit, catat hero pembanding, ciri yang harus terbaca di layar, bagian yang bisa memakai aset atau logic lama, dan bagian yang memerlukan pekerjaan khusus.

| Aspek | Epic | Legendary |
|---|---|---|
| Siluet dan kostum | Gunakan Caelis atau Liura sebagai acuan. Pilih satu aksen yang langsung menjelaskan peran hero, misalnya bilah prisma pada busur Iona. Beri aksen itu ruang dengan potongan pakaian sederhana. | Rancang kostum yang sudah menarik pada pose idle. Beri bentuk luar yang khas pada bahu, kerah, atau jatuhnya kain. Hubungkan potongan itu dengan cara hero memakai senjatanya. Pusatkan detail pada wajah dan alat yang paling sering terlihat saat beraksi. |
| Kit | Pusatkan permainan pada satu mekanik yang mudah dijelaskan. Weapon, pasif, aktif, dan platform dapat memakai atau mengisi efek yang sama. Manfaatkan pola proyektil, buff, atau pemicu yang sudah ada. | Mekanik khas dapat melibatkan beberapa fase yang saling berhubungan. Tentukan apa yang dilakukan pemain dan bagaimana mereka mengenali perpindahan fase sebelum menambah logic khusus. |
| Rig, animasi, VFX dan SFX | Adaptasi gerakan hero dengan senjata sejenis. Satu gerakan serang bisa melayani beberapa skill. Tempatkan kilatan atau bunyi singkat pada saat efek khas terpicu. | Alokasikan gerak properti, pose, serta VFX dan SFX khusus pada momen yang perlu dibedakan pemain, misalnya saat senjata menancap, ditarik, lalu terlepas. |

Pada **Iona (konsep Epic)**, bilah kaca pucat pada busur kayu menjadi aksen utamanya. Glass Arrow memakai prisma Refraction saat tersedia. Clearshot yang mengalahkan target dan perfect landing di Prism Perch mengisi stok prisma yang sama.

Pada **Vela (konsep Legendary)**, harpun, kabel, dan gulungan di pinggang membentuk siluet sekaligus menjelaskan permainan. Harpun mengikuti target yang tertancap sampai Vela mendarat dan menariknya. **Allain** memberi acuan Legendary yang sudah ada di roster, dengan tanda Anomaly Sign pada musuh dan efek Anomaly Collapse saat tanda terpicu.

Referensi visual di workspace pendamping `AetherJump AI` ada di `HeroAssets/Iona/Portraits/Iona_Chibi_v1.png` dan `HeroAssets/Vela/Portraits/Vela_Chibi_v1.png`.

### Menilai daya tarik visual sebelum rig

- Sandingkan chibi baru dengan hero Epic dan Legendary pada tinggi battle, garis pijak, pose idle, dan latar yang sebanding. Nilai dulu tanpa VFX. Gunakan proporsi Liura serta standar outline, tangan, kaki, dan rendering yang sama untuk kedua rarity.
- Pada Epic, cek apakah aksen utamanya langsung terbaca saat diperkecil. Pada Legendary, tutupi senjatanya sebentar dan lihat apakah potongan kostumnya masih bisa dikenali. Tampilkan lagi senjatanya dan periksa apakah bentuk senjata, tangan yang memakainya, dan properti pendukung terbaca sebagai satu desain. Jika ciri khas hilang di ukuran battle, perbaiki siluet, kontras, atau pose sebelum menambah ornamen.
- Bandingkan properti dengan hero yang sudah ada. Gulungan kabel di pinggang menjelaskan cara Vela menarik harpun. Pada Silas, gulungan serupa membuat keduanya tampak terlalu dekat. Mantel berlipit pada satu bahu memberi Silas siluet penjahit kerajaan. Tiga jahitan silang pada sabuknya tersambung ke mata Needle, sementara bilah lebar dan gagang oval membuat Shear mudah dikenali.
- Gunakan desain terakhir yang disetujui sebagai acuan bersama untuk portrait anime dan chibi. Ketika satu versi direvisi, cocokkan sisi tubuh, bentuk kostum, letak properti, dan jalur benang atau kabel pada versi pasangannya saat revisi berikutnya.

Tentukan damage dan charge dari peran kit. Gunakan `$aetherjump-balancing` untuk growth kartu.

## Blueprint yang bisa dipakai ulang

| Bagian | Yang perlu diisi |
|---|---|
| Identitas | Nama, class, gender, tinggi (cm), umur, rarity, tema dan senjata. |
| Arah visual | Referensi outfit, palet, siluet, ciri wajah, cara memegang senjata, hero pembanding untuk proporsi dan gerakan. |
| Stat hero | HP, ATK, DEF dan stat kritikal yang relevan pada level hero 1, progres per level hero, breakthrough dan shard sesuai rarity. |
| Weapon Stage 1–4 | Satu nama tampilan, ID unik per stage. Catat sasaran, aksi tiap hit, dan apa yang berubah saat stage naik. |
| Passive | Pemicu, penerima efek, nilai level 1, serta durasi, stack, batas dan aturan refresh bila ada. |
| Skill aktif | Biaya charge, cara memilih target, jumlah hit, damage atau efek per target, serta scaling dari stat hero. |
| Platform | Efek saat perfect landing, posisi atau area efek, interaksi dengan stage, dan apa yang dinaikkan kartu platform. |

Jika pengguna meminta usulan nama atau konfirmasi mekanik, sajikan opsi bersama dampaknya sebelum merakit kit terkait. Bedakan nilai yang telah dipilih dari usulan yang masih terbuka. Gunakan hero pembanding untuk gaya dan struktur. Rarity, senjata, serta mekanik hero baru mengikuti brief-nya sendiri.

## Dari portrait ke animasi

1. Buat **portrait anime** untuk detail wajah, kostum, dan senjata, lalu **chibi full-body** yang tetap terbaca pada ukuran gameplay. Pakai Liura sebagai patokan ukuran kepala terhadap torso, panjang pinggang ke kaki, ukuran tangan/kaki, serta tinggi total. Untuk Allain, wajah laki-laki mengacu ke Kael/Assassin. Jaga ciri visual proyek berupa telapak tangan flat dengan siluet menyatu tanpa detail jari terpisah, serta kaki dan sepatu sederhana.
2. Siapkan sprite transparan beserta bagian yang tersembunyi di pose netral agar sambungan tetap tertutup saat bergerak. PhotoCraft dapat dipakai untuk pekerjaan ini. Di Rigby2D, bandingkan hierarki tulang, pivot kaki, slot wajah, dan titik pegang senjata dengan rig acuan. Simpan sumber `.rigby` yang dapat diedit. Bagi bobot mesh di antara tulang yang bersebelahan pada pinggang, kain, dan anggota tubuh yang perlu melengkung. Pertahankan siluet chibi awal pada pose netral. Untuk Allain, batang staff dan panel jubah depan berada di depan badan, dengan genggaman menutup batang di titik pegang.
3. Ambil pose kunci, timing, easing, dan transisi dari hero pembanding. Siapkan pose hadap depan saat melompat dan ekspresi terpisah untuk idle dan hurt. Cocokkan nama animasi, kapitalisasi, loop, serta clip lanjutan dengan binding yang dibaca prefab. Ekspor skeleton, atlas, dan tekstur, lalu impor sebagai `SkeletonDataAsset`.
4. Bandingkan hero baru dan pembanding di Game View pada kamera, garis pijak, dan fase animasi yang sama. Lihat idle, puncak lompatan, serangan dan hurt. Cocokkan tinggi kepala, letak pinggang, panjang kaki, titik genggam, serta urutan gambar ketika kain dan senjata bergerak.

## Kit, kartu, dan perilisan

- Rakit `HeroUnitConfig` dengan avatar, clip, stat, rarity, empat skill weapon, passive, aktif, dan platform unik. Telusuri setiap `SkillConfig` ke `AbilityConfig` dan prefab yang menyampaikan efek. Gunakan perilaku Rush yang sudah ada bila cocok. Untuk summon, tentukan faction, spawner, HP, health bar, aksi, dan animasi sesuai desain. Minion tanpa serangan seperti Anomaly Entity memakai idle dan death.
- Buat icon hero, icon tiap skill, icon dan sprite platform, serta VFX/SFX sesuai aksi. Periksa ukuran icon di slot UI yang sebenarnya. Uji keterbacaan serangan, tanda di musuh, indikator stack, dan area efek di depan looping background. Jika ada heal, cocokkan teks pemulihan dengan HP yang benar-benar dipulihkan.
- Untuk desain sprite platform, pencocokan ukuran dengan Allain, dan uji tumpukan di Play Mode, ikuti [redesign platform AetherJump](../aetherjump-redesign-platform/SKILL.md).
- Rakit deck hero dan kartu khususnya. Untuk pola Allain, satu kartu weapon menaikkan keempat stage milik hero tersebut. Bedakan perubahan mekanik antar-stage dari kenaikan level lewat kartu. Ikuti [pedoman kartu Roguelike](../aetherjump-roguelike-cards/SKILL.md): kartu lintas hero hanya boleh mempelajari ultimate dan platform; basic attack serta passive hanya tersedia dari deck default hero aktif. Gunakan `$aetherjump-balancing` untuk besaran yang di-upgrade. Setiap level skill menambah 15% dari nilai efektif level 1.
- Daftarkan hero di character selection dan atur cara membukanya. Untuk perilisan seperti Allain, siapkan splash banner, item hadiah hero, reward pool, dan pity sesuai rarity serta desain banner. Sambungkan banner ke daftar yang dibaca Home.

## Deskripsi ability dan kartu skill hero

Tulis teks kartu dalam bahasa Inggris untuk keempat slot hero. Gunakan dua versi berikut.

- **Simple (Learn, Lv. 1).** Sebutkan pemicu, cara efek mencapai target atau diterima hero, dan power dasar beserta satuannya. Buka setiap skill platform dengan `On Perfect,`. Untuk ultimate berbiaya charge, gunakan `Spend … Charge to …`. Untuk serangan, sebut jenis yang benar sesuai prefab dan pola geraknya, misalnya `projectile`, `homing projectile`, `beam`, atau `direct attack`. Untuk heal, buff, atau summon, sebut siapa yang menerima efek atau apa yang dipanggil.
- **Hit dan stack.** Nyatakan jumlah hit atau proyektil bila menentukan cara serangan bekerja. Untuk mark, sebut serangan yang memasangnya, ambang stack, dan hit yang memicu efek lanjutan. Untuk buff seragam, tulis satu nilai per stack, batas stack, dan aturan durasi atau peluruhannya jika relevan.
- **Upgrade.** Tulis hanya nama besaran dan `power sekarang → power berikutnya` beserta satuannya. Beri baris tersendiri untuk setiap besaran yang ikut naik, termasuk efek turunan. Untuk Weapon Stage dengan damage berbeda, tampilkan nilai berurutan S1–4 di kedua sisi panah. Jika semua stage memiliki damage per hit yang sama, tampilkan satu pasangan angka dan jelaskan perbedaan jumlah hit di Simple.
- **Angka yang ditampilkan.** Isi template kartu dengan token yang didukung `GameplayDescription.HeroCards.cs`, misalnya `{power}`, `{buff}`, atau `{stages}`. Ambil nilai dari config dan evaluator gameplay pada level serta rank kartu yang sedang dipratinjau. Saat mengaudit, baca hasil `CardConfig.SimpleDescription` dan `CardConfig.UpgradeDescription` pada rank 0 untuk Lv. 1 → 2. Cek juga level berikutnya dan MAX melalui jalur kartu battle.

| Kartu | Simple | Upgrade Lv. 1 → 2 |
|---|---|---|
| Double Strafe Platform | On Perfect, fire 2 arrow projectiles in succession. Each deals 100% ATK. | Damage per arrow 100% → 115% ATK |
| Death Sign | Each Assault Dagger or Spray Dagger hit applies 1 Death Sign. If the target already has 5 stacks, the next dagger hit consumes them and triggers Back Stab, a direct attack for 180% ATK. | Back Stab damage 180% → 207% ATK |
| Sharp Shooter | On dealing damage, gain 5% ATK per stack, up to 5 stacks. Lose 1 stack every 1s. | ATK per stack 5% → 5.75% |

## Kriteria playable

Di Play Mode, pakai profil uji untuk memilih, memasang, dan memulai run dengan hero dari Home. Periksa empat weapon stage, pemicu passive, biaya dan aktivasi skill aktif, serta perfect landing kiri dan kanan. Ambil kartu lewat jalur gameplay dan cek efek pada level skill 1, 2, dan 3 dengan stat hero yang sama. Uji efek turunan, pergantian atau kedaluwarsa buff, dan reset run jika berlaku. Cocokkan rarity pada detail skill dan kartu deck dengan config hero. Untuk hero gacha, cek tampilan banner serta identitas dan rarity hadiah yang diberikan pada profil uji. Laporkan stat dasar, ringkasan kit dan hasil uji, serta tandai jalur yang masih belum teruji.

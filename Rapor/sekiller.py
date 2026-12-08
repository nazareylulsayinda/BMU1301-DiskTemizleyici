# Rapor şekillerini üretir (matplotlib). Ölçüm grafikleri Olcumler/ CSV'lerinden OKUNUR; elle sayı yazılmaz.
import csv, glob, os, statistics as st
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import FancyBboxPatch, FancyArrowPatch
plt.rcParams['font.family'] = 'Segoe UI'
KOK = os.path.dirname(os.path.abspath(__file__)); OLC = os.path.join(KOK, '..', 'Olcumler'); G = os.path.join(KOK, 'gorseller')

def kutu(ax, x, y, w, h, metin, renk, yazi='#1b1f2a', boyut=9, kalin=False):
    ax.add_patch(FancyBboxPatch((x, y), w, h, boxstyle='round,pad=0.02,rounding_size=0.08', fc=renk, ec='#3a4a66', lw=0.9))
    ax.text(x + w/2, y + h/2, metin, ha='center', va='center', fontsize=boyut, color=yazi, weight='bold' if kalin else 'normal', wrap=True)
def ok(ax, x1, y1, x2, y2, renk='#3a4a66'):
    ax.add_patch(FancyArrowPatch((x1, y1), (x2, y2), arrowstyle='-|>', mutation_scale=10, color=renk, lw=1))

# ---------------- Şekil 1: mimari ----------------
fig, ax = plt.subplots(figsize=(10, 6.6)); ax.set_xlim(0, 10); ax.set_ylim(0, 6.6); ax.axis('off')
ax.text(0.05, 6.4, 'KULLANICI MODU  ·  DiskTemizleyici.exe (Medium bütünlük, asInvoker)', fontsize=9, weight='bold', color='#1F3864')
kutu(ax, 0.1, 5.45, 4.6, 0.75, 'Arayüz (WinForms, 6 sekme)\ntara → önizle → onay → kutuya taşı', '#dbe7f7', kalin=True)
kutu(ax, 5.0, 5.45, 2.3, 0.75, 'Komut satırı\n--tara --bukum --alan ...', '#dbe7f7')
kutu(ax, 7.6, 5.45, 2.3, 0.75, 'KilitTutucu.exe\n(FileShare.None, görünür)', '#fde3c8')
mod = [('Tarama\nFindFirstFileExW\nbeyaz liste', 0.1), ('Silme\nkilit sondası\nIFileOperation', 1.75), ('Kilit\nRestart Manager\nMoveFileExW', 3.4),
       ('Alan (B4)\nGetFileInformation-\nByHandleEx', 5.05), ('Ölçüm (C1–C3)\nAPI sayacı · GetProcess-\nTimes · token', 6.7), ('Günlük + CSV\n%LOCALAPPDATA%', 8.35)]
for m, x in mod: kutu(ax, x, 4.0, 1.55, 1.05, m, '#eef3fa', boyut=8)
for m, x in mod[:5]: ok(ax, 2.4, 5.45, x + 0.78, 5.05)
ax.text(0.05, 3.62, 'Win32 / COM katmanı', fontsize=8.5, color='#555')
kutu(ax, 0.1, 2.95, 4.9, 0.6, 'kernelbase.dll · shell32 (IFileOperation, $Recycle.Bin) · rstrtmgr.dll · advapi32', '#f2f2f2', boyut=8)
kutu(ax, 5.2, 2.95, 4.7, 0.6, 'ntdll.dll: NtCreateFile · NtQueryDirectoryFileEx · NtSetInformationFile · NtSetValueKey', '#f2f2f2', boyut=8)
ok(ax, 5.0, 3.25, 5.2, 3.25); ok(ax, 3.0, 4.0, 3.0, 3.55); ok(ax, 7.5, 4.0, 7.5, 3.55)
ax.plot([0, 10], [2.65, 2.65], ls='--', color='#c00000', lw=1); ax.text(9.95, 2.7, 'syscall  (user → kernel)', ha='right', fontsize=8, color='#c00000')
ax.text(0.05, 2.35, 'KERNEL MODU', fontsize=9, weight='bold', color='#1F3864')
kk = [('I/O Manager\nIRP · IoCheckShareAccess', 0.1), ('NTFS sürücüsü\nMFT · küme · sıkıştırma\nseyrek · hard link', 2.6),
      ('Configuration Manager\nHKLM ...\\Session Manager\\\nPendingFileRenameOperations', 5.1), ('Security Reference Monitor\nACL · bütünlük düzeyi · UAC', 7.6)]
for m, x in kk: kutu(ax, x, 1.15, 2.3, 1.05, m, '#e4dcf3', boyut=8)
ok(ax, 7.5, 2.95, 7.5, 2.2); ok(ax, 2.5, 2.95, 1.2, 2.2); ok(ax, 2.4, 1.65, 2.6, 1.65)
kutu(ax, 2.6, 0.1, 4.6, 0.75, 'Sonraki açılışta: smss.exe kuyruğu programlar açılmadan önce uygular (B3)', '#fde3c8', boyut=8)
ok(ax, 6.2, 1.15, 5.6, 0.85)
fig.tight_layout(); fig.savefig(os.path.join(G, 'sekil_mimari.png'), dpi=200); plt.close(fig)

# ---------------- Şekil: 5 OS şeması ----------------
fig, ax = plt.subplots(figsize=(10, 3.5)); ax.set_xlim(0, 10); ax.set_ylim(0.3, 4.2); ax.axis('off')
kutu(ax, 3.3, 3.35, 3.4, 0.7, 'Ortak soru: "Kullanılan bir dosyayı güvenle silip\nyer açabilir miyim, ve bunu kim denetler?"', '#dbe7f7', kalin=True, boyut=9)
oss = [('Windows (064)', 'Paylaşım kipi → hata 32\nRestart Manager\nMoveFileEx + smss.exe\n$Recycle.Bin\\<SID>\nACL + UAC + bütünlük', '#fde3c8'),
       ('Linux (065)', 'unlink: açık dosya da\nsilinir; inode son\nhandle kapanınca boşalır\n/proc/*/fd · Trash', '#e3f0e0'),
       ('macOS (066)', 'POSIX unlink\nAPFS anlık görüntüleri\ntemizlenebilir alan\nSIP + Tam Disk Erişimi', '#eef3fa'),
       ('Android (067)', 'Uygulama başına UID\nSELinux · FUSE/\nMediaProvider\nönbellek kotası', '#e4dcf3'),
       ('iOS (068)', 'Sandbox kabı\nPhotoKit + onay\ntemizlenebilir alan\nsistem boşaltır', '#f2f2f2')]
for i, (b, t, r) in enumerate(oss):
    x = 0.1 + i * 2.0
    kutu(ax, x, 2.45, 1.8, 0.45, b, r, kalin=True, boyut=9); kutu(ax, x, 1.05, 1.8, 1.3, t, '#ffffff', boyut=8)
    ok(ax, 5.0, 3.35, x + 0.9, 2.9)
ax.text(5, 0.62, 'Kilit sorunu Windows\'a özgü (paylaşım kipi); Unix ailesinde unlink semantiği onu ortadan kaldırır; mobilde temizliği işletim sistemi yapar.', ha='center', fontsize=8, style='italic', color='#333')
fig.tight_layout(); fig.savefig(os.path.join(G, 'sekil_os.png'), dpi=200); plt.close(fig)

# ---------------- Şekil: ölçüm grafiği (CSV'den) ----------------
def oku(desen):
    f = sorted(glob.glob(os.path.join(OLC, desen)))[-1]
    return list(csv.reader(open(f, encoding='utf-8-sig'), delimiter=';'))
def sayi(x): return float(x.replace(',', '.'))
oz = oku('karsilastir_ozet_*.csv'); h = oz[0]
ad = [r[0].split('·')[0].strip() + '\n' + r[0].split('·')[1].strip().replace('FindFirstFileExW ', 'FindFirstFileExW\n') for r in oz[1:]]
sure = [sayi(r[h.index('Süre ort ms')]) for r in oz[1:]]; ss = [sayi(r[h.index('Süre ss')]) for r in oz[1:]]
ker = [sayi(r[h.index('Kernel ort ms')]) for r in oz[1:]]; kss = [sayi(r[h.index('Kernel ss')]) for r in oz[1:]]
n = int(oz[1][h.index('n')]); dosya = int(oz[1][h.index('Dosya')])
ts = oku('tasima_kutu_2026*.csv'); th = ts[0]
tas = [sayi(r[th.index('Taşıma: boş alan farkı (B)')]) / 1048576 for r in ts[1:]]
kutuA = [sayi(r[th.index('Taşıma: kutu artışı (B)')]) / 1048576 for r in ts[1:]]
sil = [sayi(r[th.index('Kalıcı silme: boş alan farkı (B)')]) / 1048576 for r in ts[1:]]
fig, (a1, a2) = plt.subplots(1, 2, figsize=(10, 3.6), gridspec_kw={'width_ratios': [1.25, 1]})
x = range(len(ad)); w = 0.38
a1.bar([i - w/2 for i in x], sure, w, yerr=ss, capsize=4, color='#2a6fdb', label='Duvar saati')
a1.bar([i + w/2 for i in x], ker, w, yerr=kss, capsize=4, color='#8e6bd1', label='Kernel CPU')
a1.set_xticks(list(x)); a1.set_xticklabels(ad, fontsize=7.5); a1.set_ylabel('ms'); a1.legend(fontsize=8, loc='lower right')
a1.set_title(f'(a) Numaralandırma yöntemleri · %TEMP%, ' + f'{dosya:,}'.replace(',', '.') + f' dosya · n={n}', fontsize=9)
a1.spines[['top', 'right']].set_visible(False)
etk = ['Taşımada\nboş alan', 'Taşımada\nkutu', 'Kutudan silince\nboş alan']
vals = [st.mean(tas), st.mean(kutuA), st.mean(sil)]; errs = [st.stdev(tas), st.stdev(kutuA), st.stdev(sil)]
a2.bar(etk, vals, yerr=errs, capsize=4, color=['#c0504d', '#9aa3b2', '#2a9d8f'])
for i, v in enumerate(vals): a2.text(i, v + (0.6 if v >= 0 else -1.6), f'{v:+.2f} MB'.replace('.', ','), ha='center', fontsize=8)
a2.axhline(0, color='#333', lw=0.8); a2.set_ylabel('MB (değişim)'); a2.set_ylim(-3, 24)
a2.set_title(f'(b) 20 × 1 MB demo dosyası kutuya taşındı · n={len(tas)}', fontsize=9); a2.tick_params(axis='x', labelsize=7.5)
a2.spines[['top', 'right']].set_visible(False)
fig.tight_layout(); fig.savefig(os.path.join(G, 'sekil_olcum.png'), dpi=200); plt.close(fig)
print('tamam')

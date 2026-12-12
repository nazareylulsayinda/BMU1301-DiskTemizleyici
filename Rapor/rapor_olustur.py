# -*- coding: utf-8 -*-
"""
Raporu bölümün Word şablonundan üretir.
 - Şablonun kendi biçimleri (kapak, tablolar, başlık stilleri, onay kutuları) korunur.
 - Gri yönerge metinleri ve "Şablon nasıl kullanılır" kutusu silinir.
 - Bütün ölçüm sayıları ../Olcumler/*.csv dosyalarından OKUNUR; elle sayı yazılmaz.
Kullanım:  python rapor_olustur.py <sablon.docx> <cikti.docx>
"""
import copy, csv, glob, os, statistics as st, sys
import docx
from docx.shared import Pt, Cm, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml.ns import qn
from docx.oxml import OxmlElement
from docx.table import Table
from docx.text.paragraph import Paragraph

SABLON, CIKTI = sys.argv[1], sys.argv[2]
KOK = os.path.dirname(os.path.abspath(__file__))
OLC = os.path.join(KOK, '..', 'Olcumler')
GORSEL = os.path.join(KOK, 'gorseller')
DEPO = os.environ.get('DEPO_URL', 'https://github.com/nazareylulsayinda/BMU1301-DiskTemizleyici')

# ============================================================ ölçümleri oku
def oku(desen):
    f = sorted(glob.glob(os.path.join(OLC, desen)))[-1]
    return os.path.basename(f), list(csv.reader(open(f, encoding='utf-8-sig'), delimiter=';'))
def s(x): return float(x.replace(',', '.'))
def tr(x, n=1):
    """Türkçe sayı biçimi: binlik nokta, ondalık virgül."""
    t = f'{x:,.{n}f}'
    return t.replace(',', '§').replace('.', ',').replace('§', '.')
def kolon(tablo, ad): i = tablo[0].index(ad); return [s(r[i]) for r in tablo[1:]]
def ozet(v): return st.mean(v), (st.stdev(v) if len(v) > 1 else 0.0)

f_tara, tara = oku('tara_turlar_*.csv')
T = {k: ozet(kolon(tara, k)) for k in ['Süre ms', 'Kernel ms', 'User ms', 'Kernel %', 'Bağlam değişimi', 'Toplam API', 'Dosya', 'Mantıksal (B)']}
N_TARA = len(tara) - 1
f_api, api = oku('tara_api_top10_*.csv')
f_kar, kar = oku('karsilastir_ozet_*.csv')
f_tas, tas = oku('tasima_kutu_2026*.csv')
TS = {k: ozet(kolon(tas, k)) for k in ['Taşıma süre ms', 'Kernel ms', 'User ms', 'Bağlam değişimi', 'Taşıma: boş alan farkı (B)',
                                       'Taşıma: kutu artışı (B)', 'Kalıcı silme: boş alan farkı (B)', 'Taşınan mantıksal (B)']}
N_TAS = len(tas) - 1
f_alan, alan = oku('alan_dosyalar_*.csv')
f_aoz, aoz = oku('alan_ozet_*.csv')
A_TOP = dict(zip(aoz[0], aoz[-1]))
f_bk = sorted(glob.glob(os.path.join(OLC, 'bukum_2026*.txt')))[-1]
bukum = open(f_bk, encoding='utf-8-sig').read()
import re
RM_PID = re.search(r'PID (\d+) · KilitTutucu', bukum).group(1)
KUYRUK = re.search(r'PendingFileRenameOperations\(\+2\): (\d+) girdi', bukum).group(1)
# 11.12.2026 yönetici provası (B3 yönetici, C6 geri yükleme noktası, Kart 6) ve Process Monitor izi (C1)
yon = open(os.path.join(OLC, 'yonetici_provasi_20261211.txt'), encoding='utf-8-sig').read()
Y_SONRA, Y_ONCE = re.search(r'PendingFileRenameOperations\(\+2\): (\d+) girdi \(önce (\d+)\)', yon).groups()
assert 'MoveFileExW(DELAY_UNTIL_REBOOT) → BAŞARILI' in yon and 'eklenen girdi geri alındı' in yon and 'Win32 kodu 112' in yon
pm = open(os.path.join(OLC, 'procmon_c1_20261211.txt'), encoding='utf-8-sig').read()
PM = lambda desen: re.search(desen, pm).group(1)
PM_RA = PM(r'"Read Attributes, Synchronize": ([\d.]+)')
PM_CF = PM(r'CreateFileW ([\d.]+) × 2')
PM_QSI = PM(r'QueryStandardInformationFile: ([\d.]+)')
PM_FIND, PM_QD = re.search(r'= [\d.]+ × 2 = ([\d.]+) Win32 çağrısı  ↔  yalnız ([\d.]+) QueryDirectory', pm).groups()
_mft = re.search(r'([\d.]+)  \$Mft', pm); PM_MFT = _mft.group(1) if _mft else '0'
_top = [l.split(';')[1] for l in open(os.path.join(OLC, 'procmon_c1_top10_20261211.csv'), encoding='utf-8-sig').read().splitlines()[1:] if l.strip()]
PM_TOP = ', '.join(_top)

# ============================================================ şablonu aç
d = docx.Document(SABLON)
govde = d.element.body
el = list(govde.iterchildren())
P = lambda i: Paragraph(el[i], d)

def metni_degistir(p, eski, yeni):
    for r in p.runs:
        if eski in r.text: r.text = r.text.replace(eski, yeni); return True
    return False

def hucre_yaz(hucre, metin, kalin=None):
    """Hücrenin ilk paragrafının ilk run biçimini koruyup metni değiştirir."""
    p = hucre.paragraphs[0]
    for fazla in hucre.paragraphs[1:]: fazla._p.getparent().remove(fazla._p)
    runs = p.runs
    if not runs: r = p.add_run(metin)
    else:
        r = runs[0]; r.text = metin
        for x in runs[1:]: x._r.getparent().remove(x._r)
    r.font.color.rgb = None
    if kalin is not None: r.bold = kalin
    return r

def isaretle(sdt_kapsayan):
    """Şablondaki w14 onay kutularını işaretler (☐ → ☒)."""
    for sdt in sdt_kapsayan.iter(qn('w:sdt')):
        yield sdt
def kutuyu_isaretle(sdt):
    for c in sdt.iter('{http://schemas.microsoft.com/office/word/2010/wordml}checked'):
        c.set('{http://schemas.microsoft.com/office/word/2010/wordml}val', '1')
    for sym in sdt.iter(qn('w:sym')): sym.set(qn('w:char'), '2612')

# ============================================================ kapak
metni_degistir(P(10), '[Proje No]', 'No 064')
metni_degistir(P(10), '[Proje Adı]', 'Disk Temizleyici (Windows): Kilitli Dosya ve Yeniden Başlatmada Silme')
kapak = Table(el[12], d)
hucre_yaz(kapak.rows[0].cells[1], ': Nazar Eylül SAYINDA')
hucre_yaz(kapak.rows[1].cells[1], ': [Öğrenci No]')
hucre_yaz(kapak.rows[5].cells[1], ': 13.12.2026')
hucre_yaz(kapak.rows[6].cells[1], ': 17.12.2026')

# ============================================================ proje bilgileri
bilgi = Table(el[17], d)
hucre_yaz(bilgi.rows[0].cells[1], '064 · C4 Disk Temizleyici (Windows): Kilitli Dosya ve Yeniden Başlatmada Silme')
grup = bilgi.rows[1].cells[1]
kutular = list(grup._tc.iter(qn('w:sdt')))
kutuyu_isaretle(kutular[3])                       # Genel, A, B, C → C
for r in grup.paragraphs[0].runs:
    if '[★★★]' in r.text: r.text = r.text.replace('[★★★]', '★★')
hucre_yaz(bilgi.rows[2].cells[1], 'Windows 11 Home 10.0.26300 (x64, NTFS), kendi bilgisayarım · C# / .NET 8 (WinForms), xUnit')
hucre_yaz(bilgi.rows[3].cells[1], DEPO)

pc = Table(el[20], d)
PC_KANIT = {1: 'Bölüm 2, 3; Şekil 1',
            2: 'Bölüm 4.2–4.4; Tablo 1–3',
            3: 'Bölüm 2.2–2.3; Şekil 1',
            4: 'Bölüm 4.1–4.3; Tablo 2, Şekil 3',
            5: 'Bölüm 4.1; Tablo 1, Şekil 2',
            6: 'Bu rapor; sunum (17.12.2026)',
            7: 'Bölüm 3.2–3.3 (Restart Manager, IFileOperation, MIC)'}
for i, k in PC_KANIT.items():
    for sdt in pc.rows[i].cells[0]._tc.iter(qn('w:sdt')): kutuyu_isaretle(sdt)
    hucre_yaz(pc.rows[i].cells[3], k)

# Beyan: ad ve tarih (imza öğrencinin)
beyan = Table(el[22], d)
son = beyan.rows[0].cells[0].paragraphs[-1]
for r in son.runs:
    if r.text.startswith('……………………………'): r.text = 'Nazar Eylül SAYINDA    '
    elif r.text.startswith('…… / …… / 2026'): r.text = '13 / 12 / 2026'

# ============================================================ yardımcılar
SABLON_ALT_YAZI = copy.deepcopy(el[43])           # "Tablo 1. [...]" biçimli başlık paragrafı
SABLON_TABLO = copy.deepcopy(el[44])              # Tablo 1'in biçimi (başlık satırı + gövde satırı)

def yeni_p(once, metin='', stil=None):
    p = d.add_paragraph()
    once.addprevious(p._p)
    if stil:   # şablondaki stil kimliği doğrudan verilir (ör. Heading2)
        ps = OxmlElement('w:pStyle'); ps.set(qn('w:val'), stil); p._p.get_or_add_pPr().insert(0, ps)
    if metin: yaz(p, metin)
    return p

def yaz(p, metin):
    """**kalın** ve `kod` işaretlerini destekleyen basit yazıcı."""
    parca = re.split(r'(\*\*[^*]+\*\*|`[^`]+`)', metin)
    for x in parca:
        if not x: continue
        if x.startswith('**'): r = p.add_run(x[2:-2]); r.bold = True
        elif x.startswith('`'):
            r = p.add_run(x[1:-1]); r.font.name = 'Consolas'; r.font.size = Pt(10.5)
            continue
        else: r = p.add_run(x)
        r.font.name = 'Times New Roman'
    return p

def baslik2(once, metin):
    p = yeni_p(once, stil='Heading2'); p.add_run(metin); return p

def alt_yazi(once, metin):
    a = copy.deepcopy(SABLON_ALT_YAZI); once.addprevious(a)
    p = Paragraph(a, d); p.runs[0].text = metin
    return p

def tablo(once, basliklar, satirlar, genislik, kalin_ilk=False, hizala=None):
    t = copy.deepcopy(SABLON_TABLO)
    trs = t.findall(qn('w:tr')); bas, gov = trs[0], trs[1]
    for x in trs: t.remove(x)
    grid = t.find(qn('w:tblGrid'))
    for g in list(grid): grid.remove(g)
    for w in genislik:
        gc = OxmlElement('w:gridCol'); gc.set(qn('w:w'), str(w)); grid.append(gc)
    tw = t.find(qn('w:tblPr')).find(qn('w:tblW'))
    if tw is not None: tw.set(qn('w:w'), str(sum(genislik))); tw.set(qn('w:type'), 'dxa')
    def satir(model, degerler, baslik=False):
        tr_ = copy.deepcopy(model); tcs = tr_.findall(qn('w:tc')); ornek = tcs[0]
        for x in tcs: tr_.remove(x)
        for j, v in enumerate(degerler):
            tc = copy.deepcopy(ornek); tr_.append(tc)
            tc.find(qn('w:tcPr')).find(qn('w:tcW')).set(qn('w:w'), str(genislik[j]))
            from docx.table import _Cell
            c = _Cell(tc, None); r = hucre_yaz(c, str(v))
            if not baslik and kalin_ilk and j == 0: r.bold = True
            if hizala and hizala[j] == 'R':
                c.paragraphs[0].alignment = WD_ALIGN_PARAGRAPH.RIGHT
        t.append(tr_)
    satir(bas, basliklar, True)
    for r in satirlar: satir(gov, r)
    once.addprevious(t)
    return t

def resim(once, yol, gen_cm):
    p = yeni_p(once); p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    pf = p.paragraph_format; pf.keep_with_next = True; pf.space_after = Pt(2)
    p.add_run().add_picture(yol, width=Cm(gen_cm))
    return p

def kod(once, satirlar):
    for i, x in enumerate(satirlar):
        p = yeni_p(once); pf = p.paragraph_format
        pf.space_after = Pt(0); pf.space_before = Pt(4) if i == 0 else Pt(0); pf.line_spacing = 1.0
        pf.keep_with_next = i < len(satirlar) - 1
        p.alignment = WD_ALIGN_PARAGRAPH.LEFT
        r = p.add_run(x if x else ' '); r.font.name = 'Consolas'; r.font.size = Pt(8.5)
        sh = OxmlElement('w:shd'); sh.set(qn('w:val'), 'clear'); sh.set(qn('w:color'), 'auto'); sh.set(qn('w:fill'), 'F2F2F2')
        p._p.get_or_add_pPr().append(sh)
    yeni_p(once).paragraph_format.space_after = Pt(2)

def sil(*idx):
    for i in idx:
        if el[i].getparent() is not None: el[i].getparent().remove(el[i])

# ============================================================ sayılar
tS, tK, tU, tKP, tB, tA = T['Süre ms'], T['Kernel ms'], T['User ms'], T['Kernel %'], T['Bağlam değişimi'], T['Toplam API']
DOSYA = int(T['Dosya'][0]); GB = T['Mantıksal (B)'][0] / 1024**3
tasBos, tasKutu, silBos = TS['Taşıma: boş alan farkı (B)'], TS['Taşıma: kutu artışı (B)'], TS['Kalıcı silme: boş alan farkı (B)']
kar_h = kar[0]
def K(r, ad): return s(r[kar_h.index(ad)])
KAR = [(r[0], K(r, 'Süre ort ms'), K(r, 'Süre ss'), K(r, 'Kernel ort ms'), K(r, 'Kernel ss'), K(r, 'Bağlam ort'), K(r, 'API ort')) for r in kar[1:]]
KAR_DOSYA = int(kar[1][kar_h.index('Dosya')])
A_MANT, A_DISK, A_NAIF = int(A_TOP['Mantıksal (B)']), int(A_TOP['Diskte gerçek (B)']), int(A_TOP['Naif tahmin (B)'])
MB = lambda b: tr(b / 1048576, 1)

# ============================================================ ÖZET
ozet_p = el[26]
yeni_p(ozet_p, (
    'Bu projede Windows 10/11 için geçici dosyaları, tarayıcı önbelleklerini ve günlükleri bulan, önce önizleme gösteren ve '
    'onay alınca dosyaları Geri Dönüşüm Kutusu\'na taşıyan bir disk temizleyici C# / .NET 8 ile geliştirilmiştir. Tarama '
    'FindFirstFileExW, taşıma IFileOperation ile yapılır. Silinemeyen dosyada paylaşım ihlali (ERROR_SHARING_VIOLATION, 32) '
    'yakalanır, dosyayı tutan process Restart Manager ile bulunur ve dosya MoveFileExW ile yeniden başlatmada silinmek üzere '
    'sıraya konabilir. Dosyaların mantıksal boyutu diskte kapladıkları alanla karşılaştırılır. '
    f'{tr(DOSYA, 0)} dosyalık taramada ({N_TARA} tekrar) süre {tr(tS[0], 0)} ± {tr(tS[1], 0)} ms ölçülmüş, CPU süresinin '
    f'%{tr(tKP[0])} ± {tr(tKP[1])}\'i kernel modunda geçmiştir. 20 MB demo dosyasını kutuya taşımak boş alanı artırmamış '
    f'({tr(tasBos[0] / 1048576, 2)} MB), yer ancak kutudan kalıcı silmede açılmıştır (+{tr(silBos[0] / 1048576, 2)} MB). '
    f'Demo klasöründe dosya boyutlarının toplamı {MB(A_MANT)} MB iken diskte kaplanan alan {MB(A_DISK)} MB\'tır.'))
metni_degistir(P(28), '[3–5 kelime]', 'dosya sistemi, paylaşım kipi, Restart Manager, NTFS, Geri Dönüşüm Kutusu')

# ============================================================ 1. GİRİŞ
o = el[30]
yeni_p(o, 'Windows\'ta geçici dosyalar, tarayıcı önbellekleri ve günlükler zamanla gigabaytlarca yer tutar. Yaygın temizleyiciler '
          '"şu kadar yer kazanıldı" der; ancak (i) başka bir programın açık tuttuğu dosyada sessizce başarısız olur, (ii) Geri '
          'Dönüşüm Kutusu\'na taşımayı yer açmak sanır, (iii) dosya boyutlarının toplamını diskte gerçekten açılacak alan sanır ve '
          'bazıları (iv) kayıt defterini "temizleyerek" sisteme risk getirir.')
yeni_p(o, '**Amaç**, işletim sisteminin bu davranışlarını gizlemeyen, ölçen ve gerekçesiyle gösteren güvenli bir araçtır: yalnız beyaz '
          'listedeki klasörlere dokunur, önce önizleme gösterir, onay alır ve geri alınabilir biçimde kutuya taşır; kilitli dosyada '
          'Windows\'un gerçek hata kodunu ve dosyayı tutan process\'i gösterir; kazanılan alanı, taranan dosya sayısını, süreyi, '
          'kernel/user CPU süresini, bağlam değişimini ve system call sayısını ölçer. Proje, katalogda belirtilen H1, H12 ve H14 '
          'haftalarının İS kavramlarına dayanır: dosya sistemi, inode ve handle, silme semantiği, koruma ve mobilde uygulama yalıtımı.')
yeni_p(o, '**Kapsam dışı (bilerek):** kayıt defteri temizliği (B5, Bölüm 3.3), process sonlandırma, servis, zamanlanmış görev, '
          'otomatik başlatma ve gizli kip. Program yalnız kullanıcı açınca çalışır ve her işlemi düz metin günlüğe yazar (C5).')
yeni_p(o, '**Başarı ölçütleri:** (1) kilitli dosyada hata kodu 32 ve tutan process\'in PID\'i, dosyayı kilitleyen demo programının '
          'PID\'iyle aynı çıkmalı; (2) beyaz liste dışındaki, junction arkasındaki ya da taramadan sonra değişen hiçbir dosya '
          'taşınmamalı (otomatik testler); (3) her ölçüm en az 5 tekrarlı, ortalama ± standart sapma ile verilmeli; '
          '(4) 50.000\'den fazla dosyada arayüz donmamalı.')
sil(30, 31)

# ============================================================ 2. TASARIM
o = el[33]
baslik2(o, '2.1 Dokunulan işletim sistemi mekanizmaları')
yeni_p(o, '**Dosya sistemi (NTFS):** dizin numaralandırma, MFT kaydı, küme (cluster) ayırma, NTFS sıkıştırması, seyrek (sparse) '
          'dosya ve hard link [1]. **Handle ve paylaşım kipi:** bir dosyayı açan process\'in verdiği FILE_SHARE_* bayrakları, '
          'sonraki açılışlarda I/O Manager tarafından (IoCheckShareAccess) denetlenir [2]. **System call yolu:** Win32 → ntdll → '
          'syscall → I/O Manager → NTFS sürücüsüne IRP. **Kayıt defteri ve açılış:** MoveFileEx\'in yazdığı '
          'PendingFileRenameOperations değeri, açılışta Session Manager (smss.exe) tarafından uygulanır. **Güvenlik:** ACL, UAC, '
          'bütünlük düzeyi (Mandatory Integrity Control) ve UIPI. **Process/thread:** tarama ve taşıma arka plan thread\'inde, '
          'COM nesnesi IFileOperation ayrı bir STA thread\'inde çalışır; bağlam değişimi thread başına sayılır.')
baslik2(o, '2.2 Mimari ve akış')
yeni_p(o, 'Çözüm üç projeden oluşur: WinForms uygulaması DiskTemizleyici, dosyayı FileShare.None ile tutan görünür konsol demosu '
          'KilitTutucu ve xUnit test projesi. Uygulama Tarama, Silme, Kilit, Alan, Ölçüm ve Arayüz modüllerine ayrılır; bütün '
          'Win32 bildirimleri tek dosyada (Native/NativeMethods.cs) SetLastError ve SafeHandle ile tutulur (Şekil 1). Ana akış: '
          '**tara → önizle → ön denetim → onay → kutuya taşı → sonuç ve ölçüm.** Kilitli kalan dosya için akış: **Restart '
          'Manager ile tutanı göster → kullanıcı kapatınca tekrar dene ya da yeniden başlatmada sil**. Aynı sınıflar komut satırından da '
          'çağrılır (Ek).')
resim(el[35], os.path.join(GORSEL, 'sekil_mimari.png'), 12.5)
sil(35)
metni_degistir(P(36), '[Sistemin mimarisi]', 'Sistemin mimarisi: kullanıcı modu modülleri, Win32/ntdll katmanı ve dokunulan kernel bileşenleri')
o = el[37]
baslik2(o, '2.3 Güvenlik tasarımı')
yeni_p(o, 'Beyaz liste yalnız katalogdaki klasörleri ve desenleri içerir (%TEMP%, Chrome/Edge/Firefox önbellekleri, thumbcache, '
          'CrashDumps, WER, %TEMP%\\*.log; yöneticiyle C:\\Windows\\Temp ve CBS günlükleri). Yollar Path.GetFullPath ile '
          'normalleştirilir, ".." içeren yol reddedilir, karşılaştırmalar OrdinalIgnoreCase yapılır (Türkçe İ/ı tuzağı). '
          'Junction/symlink klasörlerine girilmez, bulut yer tutucu dosyalar atlanır, program kendi klasörünü taramaz. Taşımadan '
          'hemen önce dosya yeniden denetlenir (var mı, boyutu/tarihi değişti mi, yolda reparse point var mı, kilitli mi). Son 24 '
          'saatte değişen dosyalar işaretsiz gelir; kuru çalıştırma modu vardır. Onay metni: "X dosya, Y MB Geri Dönüşüm '
          'Kutusu\'na taşınacak. Onaylıyor musunuz?" (varsayılan düğme Vazgeç).')
yeni_p(o, 'Başlık çubuğunda iki çalışma modu vardır. **Demo** modu yalnız aracın ürettiği deneme dosyalarını '
          '(%TEMP%\\DiskTemizleyici_Demo) tarar ve ekranda kullanıcı adını ve klasör yollarını gizler (yalnız görüntü). '
          '**Bu bilgisayar** modu gerçek kategorileri tarar ve **hiçbir dosyayı kendiliğinden işaretlemez**. İki mod aynı '
          'tarama, ön denetim ve taşıma kodunu çalıştırır; dosya değiştiren işlemler deneme dosyalarıyla gösterilir.')
baslik2(o, '2.4 Çalışma ortamı')
yeni_p(o, 'Kendi bilgisayarım (sanal makine yok): Intel Core i7-12650H, 15,7 GB RAM, Micron 3400 NVMe SSD, Windows 11 Home '
          '10.0.26300, NTFS (küme 4.096 B). Program standart kullanıcı token\'ıyla (Medium bütünlük, TokenElevationTypeLimited) '
          'çalışır; uygulama bildirimi asInvoker ve longPathAware\'dir.')

# ============================================================ 3. GERÇEKLEŞTİRME
o = el[38]
baslik2(o, '3.1 Dil, araçlar ve çekirdek')
yeni_p(o, 'C# / .NET 8 (WinForms, x64), Win32 için P/Invoke, kabuk için COM; testler xUnit (36 test) [10]. Tarama, FindFirstFileExW\'i '
          'FindExInfoBasic + FIND_FIRST_EX_LARGE_FETCH ile, özyineleme yerine açık bir yığınla çağırır. 70.000\'i aşan satır, '
          'ListView VirtualMode ile gösterilir (yalnız ekrandaki satırlar istenir); tarama ve taşıma Task.Run ile arka planda '
          'çalışır, CancellationToken ile iptal edilebilir. Kutuya taşıma IFileOperation [6] ile, FOFX_RECYCLEONDELETE | '
          'FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI | **FOF_WANTNUKEWARNING** bayraklarıyla yapılır; son '
          'bayrak, kutuya sığmayan dosyanın sessizce kalıcı silinmesini önler. Dosya başına sonuç '
          'IFileOperationProgressSink.PostDeleteItem ile alınır; başarısızlıkta SHFileOperationW yedeği vardır. '
          'Arayüz sol menülü yedi sayfadır; açık ve karanlık tema vardır. ListView, VirtualMode\'da grup göstermediği için '
          'katalogdaki kategori gruplaması yerine kategori sütunu ve kategori süzgeci kullanılır.')
baslik2(o, '3.2 Bükümler: kilitli dosya, tutan process, yeniden başlatmada silme (B1–B3)')
yeni_p(o, '**B1.** Silmeden önce dosya, silmenin isteyeceği hakla açılmaya çalışılır [3] (Kod 1). GENERIC_READ + paylaşım 0 '
          'yöntemi, silmeye izin vererek açılmış dosyaları da yanlışlıkla "kilitli" sayacağı için kullanılmadı. Kilitli dosyayı '
          'IFileOperation ile taşıma denemesi 0x80270027 döndürdü; bu kabuk kopyalama motorunun kendi kodudur, Win32 kodu gibi '
          'yorumlanmaz. Bu yüzden başarısız her dosya sondayla yeniden denetlenip gerçek neden (32) gösterilir.')
kod(o, ['// Kod 1 — Silinebilirlik sondası (Silme/KilitSondaci.cs, kısaltılmış)',
        'public static SondaSonucu Sina(string yol)',
        '{',
        '    using var h = new SafeHandleSayacli(NativeMethods.CreateFile(NativeMethods.UzunYol(yol),',
        '        NativeMethods.DELETE, NativeMethods.FILE_SHARE_ALL, IntPtr.Zero,',
        '        NativeMethods.OPEN_EXISTING, NativeMethods.FILE_FLAG_OPEN_REPARSE_POINT, IntPtr.Zero));',
        '    if (!h.Handle.IsInvalid) return new(DosyaDurumu.Bekliyor, 0, "Silinebilir");',
        '    return HataYorumla(Marshal.GetLastWin32Error());  // 32/33 Kilitli · 5 Erişim · 2/3 Yok',
        '}'])
yeni_p(o, '**B2.** Dosyayı tutan process Restart Manager [4] ile bulunur (Kod 2): her dosya için ayrı oturum açılır, RmGetList önce '
          'boş diziyle çağrılır, ERROR_MORE_DATA (234) dönerse dizi büyütülüp yeniden istenir; oturum finally içinde kapatılır. '
          'PID, ad, uygulama türü ve exe yolu gösterilir; araç process\'i asla kapatmaz, yalnız Görev Yöneticisi\'ni açabilir.')
kod(o, ['// Kod 2 — Dosyayı kim tutuyor? (Kilit/RestartManagerSorgu.cs, kısaltılmış)',
        'NativeMethods.RmStartSession(out uint oturum, 0, anahtar);',
        'try {',
        '    NativeMethods.RmRegisterResources(oturum, 1, new[] { dosyaYolu }, 0, IntPtr.Zero, 0, null);',
        '    uint kapasite = 0, neden = 0;',
        '    int hata = NativeMethods.RmGetList(oturum, out uint gereken, ref kapasite, null, ref neden);',
        '    for (int i = 0; i < 3 && hata == ERROR_MORE_DATA; i++) {    // 234: dizi küçük, büyüt',
        '        kapasite = gereken; dizi = new RM_PROCESS_INFO[kapasite];',
        '        hata = NativeMethods.RmGetList(oturum, out gereken, ref kapasite, dizi, ref neden);',
        '    }   // dizi[i]: dwProcessId, strAppName, ApplicationType',
        '} finally { NativeMethods.RmEndSession(oturum); }'])
yeni_p(o, '**B3.** "Yeniden başlatmada sil", ayrı bir onaydan ("Bu dosya bilgisayar yeniden başladığında, programlar açılmadan önce '
          'kalıcı olarak silinecek. Geri alınamaz.") sonra MoveFileExW(yol, NULL, MOVEFILE_DELAY_UNTIL_REBOOT) çağırır [5]. Eklenen '
          'yol ayrı bir dosyada tutulur; "geri al" yalnız bu aracın girdisine uygulanır. Kuyruk, .NET Registry sınıfı boş '
          'dizeleri ("sil" anlamındaki boş hedefi) kaybedebileceği için RegGetValueW ile ham bayt olarak okunup \\0\'a göre '
          'çiftlere bölünür: boş hedef = sil, "!" öneki = üzerine yaz.')
baslik2(o, '3.3 Alan analizi (B4) ve kayıt defteri temizliğinin yapılmaması (B5)')
yeni_p(o, '**B4.** Her dosya FILE_READ_ATTRIBUTES ve tam paylaşımla açılır (kilitli dosyada da çalışır); '
          'GetFileInformationByHandleEx(FileStandardInfo) [7] mantıksal boyutu (EndOfFile), ayrılan alanı (AllocationSize) ve link '
          'sayısını, FileCompressionInfo sıkıştırılmış boyutu verir; küme boyutu GetDiskFreeSpaceW ile alınır. Ölçüm sırasında '
          'bulunan önemli ayrıntı: NTFS, MFT içinde duran küçük dosyalarda AllocationSize\'ı 0 değil 8 bayta yuvarlanmış boyut '
          'olarak döndürür (65 B → 72 B). Sınıflandırma bu yüzden Kod 3\'teki kuralla yapılır.')
kod(o, ['// Kod 3 — Diskte gerçekten kaplanan alan (Alan/AlanAnalizcisi.cs, Siniflandir)',
        'a.NaifTahmin = mantiksal == 0 ? 0 : (mantiksal + kume - 1) / kume * kume;',
        'if (mantiksal == 0 && allocation == 0) { a.Tur = AlanTuru.Bos; a.Diskte = 0; }',
        'else if (seyrekMi)        { a.Tur = AlanTuru.Seyrek;        a.Diskte = sikistirilmis; }',
        'else if (sikistirilmisMi) { a.Tur = AlanTuru.Sikistirilmis; a.Diskte = sikistirilmis; }',
        'else if (mantiksal > 0 && allocation < kume) { a.Tur = AlanTuru.MftIci; a.Diskte = 0; } // küme yok',
        'else                      { a.Tur = AlanTuru.Normal;        a.Diskte = allocation; }'])
yeni_p(o, '**B5.** Kayıt defteri temizliği yapılmaz: (1) hive dosyaları anahtar silinince küçülmez, alan kazancı ≈ 0; (2) anahtarlar '
          'indeksli ağaçta arandığı için "artık" anahtarlar hızı fark edilir biçimde etkilemez; (3) bir anahtarın gerçekten sahipsiz '
          'olduğu güvenle bilinemez (COM kayıtları, dosya ilişkilendirmeleri, sürücüler) ve yanlış silmenin geri dönüşü yoktur; '
          '(4) Microsoft kayıt defteri temizleme araçlarının kullanımını desteklemez [8]; Windows\'un kendi Disk Temizleme ve '
          'Depolama Algısı araçları da kayıt defterine dokunmaz; (5) HKLM\'ye yazmak yönetici ister, en az yetki ilkesine aykırıdır. '
          'Araç kayıt defterini yalnız okur; tek yazma MoveFileEx\'in kendisi ve aracın eklediği girdinin geri alınmasıdır.')
baslik2(o, '3.4 OS katmanı ölçüm altyapısı (C1–C3)')
yeni_p(o, 'Her Win32 çağrısının yanında bir sayaç artırılır ve her API\'nin kernel\'e giden yolu tabloda tutulur (C1). İşlem '
          'öncesi/sonrası GetProcessTimes (kernel/user), GetProcessIoCounters ve NtQuerySystemInformation(SystemProcessInformation) '
          'ile kendi thread\'lerinin ContextSwitches toplamı alınır (C2). Token\'ın bütünlük düzeyi GetTokenInformation'
          '(TokenIntegrityLevel) ile SID\'in son RID\'inden (0x2000 Medium, 0x3000 High), yükseltme türü TokenElevationType ile '
          'okunur ve başlıkta gösterilir; "Yönetici olarak yeniden başlat" düğmesi programı runas fiiliyle yeni bir process olarak '
          'açar (C3). Sonuçlar zaman damgalı CSV (";" ayraçlı, tr-TR) ve JSON olarak yazılır.')
sil(38, 39)

# ============================================================ 4. TEST VE SONUÇLAR
o = el[41]
_dg = re.search(r'TOPLAM: araç ([\d.]+) dosya · Windows ([\d.]+) dosya · fark (\S+) \((%[\d,]+)\)',
                open(os.path.join(OLC, 'dogrulama_bu_bilgisayar_20261209.txt'), encoding='utf-8').read())
DG_ARAC, DG_WIN, DG_FARK = _dg.group(1), _dg.group(2), f'fark {_dg.group(3).replace("-", "−")}, {_dg.group(4)}'
baslik2(o, '4.1 Ölçüm yöntemi ve sonuçlar')
yeni_p(o, f'Her ölçüm bir ısınma turu (istatistiğe katılmaz) ve ardından {N_TARA} tekrarla, Release derlemesiyle, bilgisayar prizdeyken '
          'alındı; sonuç ortalama ± örneklem standart sapmasıdır (n − 1). Taşıma ölçümü yalnızca programın kendi ürettiği demo '
          'dosyalarıyla yapıldı (her turda yeniden üretilen 20 × 1 MB). Ham veriler teslim paketindeki Olcumler klasöründedir; '
          'ölçümler komut satırından yeniden alınabilir (Ek). Önbellek sıcaktır (ısınma turu); soğuk önbellek ölçülmedi. '
          f'Taramanın doğruluğu Windows\'un robocopy aracıyla (/L, yalnız listeler) denetlendi: aynı klasörlerde araç {DG_ARAC}, '
          f'Windows {DG_WIN} dosya saydı ({DG_FARK}; %TEMP% iki sayım arasında değişir; Olcumler/dogrulama_bu_bilgisayar_20261209.txt).')
# Tablo 1 başlığı şablonda zaten var (el[43]); onu güncelleyip tabloyu doldur.
metni_degistir(P(43), '[Ölçüm sonuçları]', 'Ölçüm sonuçları (bu bilgisayar, 08.12.2026)')
t1 = Table(el[44], d)
kosul_tara = f'Tarama, {tr(DOSYA, 0)} dosya'
kosul_kar = f'%TEMP%, {tr(KAR_DOSYA, 0)} dosya'
kosul_tas = '20 × 1 MB demo'
satirlar = [
    ('Tarama süresi', kosul_tara, N_TARA, tr(tS[0]), tr(tS[1]), 'ms'),
    ('Kernel modu CPU süresi', kosul_tara, N_TARA, tr(tK[0]), tr(tK[1]), 'ms'),
    ('User modu CPU süresi', kosul_tara, N_TARA, tr(tU[0]), tr(tU[1]), 'ms'),
    ('CPU\'nun kernel payı', kosul_tara, N_TARA, tr(tKP[0]), tr(tKP[1]), '%'),
    ('Bağlam değişimi', kosul_tara, N_TARA, tr(tB[0], 0), tr(tB[1], 0), 'adet'),
    ('Win32 API çağrısı', kosul_tara, N_TARA, tr(tA[0], 0), tr(tA[1], 0), 'adet'),
]
for r in KAR:
    ad = r[0].split('·')[0].strip()
    kisa = {'A': '.NET', 'B': 'Standard', 'C': 'Basic+LARGE_FETCH'}[ad]
    satirlar.append((f'Numaralandırma {ad} ({kisa})', kosul_kar, 5, tr(r[1]), tr(r[2]), 'ms'))
satirlar += [
    ('Kutuya taşıma süresi', kosul_tas, N_TAS, tr(TS['Taşıma süre ms'][0]), tr(TS['Taşıma süre ms'][1]), 'ms'),
    ('Taşımada C: boş alan değişimi', kosul_tas, N_TAS, tr(tasBos[0], 0), tr(tasBos[1], 0), 'B'),
    ('Taşımada kutu boyutu artışı', kosul_tas, N_TAS, tr(tasKutu[0], 0), tr(tasKutu[1], 0), 'B'),
    ('Kalıcı silmede boş alan değişimi', kosul_tas, N_TAS, '+' + tr(silBos[0], 0), tr(silBos[1], 0), 'B'),
]
model = t1.rows[1]._tr
for x in t1.rows[1:]: t1._tbl.remove(x._tr)
for v in satirlar:
    tr_ = copy.deepcopy(model); t1._tbl.append(tr_)
    from docx.table import _Row
    row = _Row(tr_, t1)
    for j, deger in enumerate(v):
        hucre_yaz(row.cells[j], str(deger))
        if j in (2, 3, 4): row.cells[j].paragraphs[0].alignment = WD_ALIGN_PARAGRAPH.RIGHT
o = el[46]   # Tablo 1'den sonra, 5. bölüm başlığından önce
yeni_p(o, f'**Bulgu 1 — iş kernel\'de:** tarama süresinin %{tr(tKP[0])}\'i kernel modunda geçti: asıl işi (dizin okuma, '
          'dosya bilgisi) NTFS yapar. '
          f'**Bulgu 2 — taşımak yer açmaz:** {N_TAS} tekrarın hepsinde kutu tam 20 MB büyüdü, boş alan ise '
          f'{tr(tasBos[0] / 1024, 1)} ± {tr(tasBos[1] / 1024, 1)} KB azaldı (kutunun $I meta dosyaları ve o anki diğer disk '
          f'etkinliği). Yer ancak kutudan kalıcı silmede açıldı (+{tr(silBos[0] / 1048576, 2)} MB). Nedeni: aynı birimde kutuya '
          'taşıma, dosyanın $Recycle.Bin\\<SID>\\$R… adına yeniden adlandırılmasıdır (NtSetInformationFile → IRP_MJ_SET_INFORMATION); '
          'veri kümeleri yerinde kalır. Bu yüzden araç "taşınan boyut" ile "diskte açılan alan"ı ayrı gösterir.')
yeni_p(o, f'**Bulgu 3 — yöntem karşılaştırması (Şekil 2a):** Basic + LARGE_FETCH, Standard\'dan %{tr((KAR[1][1] - KAR[2][1]) / KAR[1][1] * 100)} '
          'daha hızlıdır (kısa 8.3 adlar üretilmez, kernel\'den büyük tamponla okunur). .NET EnumerateFiles en hızlısıdır; doğrudan '
          'NtQueryDirectoryFile kullanıp kernelbase katmanını ve dosya başına WIN32_FIND_DATA kopyasını atlar. Üç yöntemde de süre '
          'büyük ölçüde kernel\'dedir; farklar birkaç standart sapma kadardır.')
resim(o, os.path.join(GORSEL, 'sekil_olcum.png'), 16)
alt_yazi(o, 'Şekil 2. (a) Üç numaralandırma yönteminin süresi ve kernel CPU süresi; (b) kutuya taşıma ve kutudan kalıcı silmede boş alan ile kutu boyutu değişimi (ortalama ± std. sapma)')

baslik2(o, '4.2 System call izi (C1)')
alt_yazi(o, f'Tablo 2. Taramada en sık çağrılan 10 Win32 API ve kernel\'e giden yolu ({tr(DOSYA, 0)} dosya, bir tur)')
api_sat = [(r[0], r[1], tr(s(r[2]), 0), r[3].replace('kernelbase → ', '').replace(' → I/O Manager', ' → IoMgr')) for r in api[1:]]
tablo(o, ['#', 'Win32 API', 'Çağrı', 'API → ntdll → kernel yolu'], api_sat, [400, 2300, 900, 5472], hizala=['L', 'L', 'R', 'L'])
yeni_p(o, 'CreateFileW ve CloseHandle sayılarının eşit olması (açılan her handle kapatıldı, sızıntı yok) ve FindFirstFileExW = '
          'FindClose = taranan klasör sayısı olması otomatik testle de denetlenir. Her Win32 çağrısı bir system call değildir: '
          'LARGE_FETCH ile FindNextFileW çoğu zaman kernelbase\'in tamponundan döner. Process Monitor ise sürücü düzeyindeki IRP\'leri '
          'gösterir (ör. CloseHandle → IRP_MJ_CLEANUP + IRP_MJ_CLOSE). **Process Monitor ile doğrulama** (11.12.2026, aynı '
          f'çalıştırmada iki tarama, her biri ≈ {PM_CF} dosya): dosya başına açılış (CreateFile, "Read Attributes") {PM_RA}; '
          f'bu, iki turun dosya sayısının toplamıyla birebir aynıdır (dosya başına tam bir açılış); QueryStandardInformationFile {PM_QSI}. Dizin okumada Win32 çağrısı {PM_FIND} iken kernel düzeyine yalnız '
          f'{PM_QD} istek indi (tampon etkisi). En sık 10 işlem, sırasıyla: {PM_TOP}. {PM_MFT} okuma NTFS\'in kendi $Mft '
          'okumasıdır; araç dosya içeriği okumaz. Tarama standart kullanıcıyla Dosya Gezgini\'nden başlatıldı ve kayıttan '
          'hiçbir olay ayıklanmadı. Ayrıntılar: Olcumler/procmon_c1_20261211.txt.')

baslik2(o, '4.3 Kilitli dosya, Restart Manager ve kuyruk (B1–B3)')
yeni_p(o, f'KilitTutucu dosyayı FileShare.None ile açtıktan sonra: sonda **hata 32** döndürdü (kutuya taşıma 0x80270027, '
          f'yeniden denetimde yine 32); Restart Manager tutan process\'i **KilitTutucu, "Konsol uygulaması"** olarak '
          f'buldu ve PID\'i ({RM_PID}) bizim başlattığımız process\'in PID\'iyle eşleşti (Şekil 3). Standart kullanıcıda '
          'MoveFileExW(DELAY_UNTIL_REBOOT) **ERROR_ACCESS_DENIED (5)** döndürdü: değer HKLM\\…\\Session Manager altındadır ve ACL\'i '
          f'yalnız Administrators ve SYSTEM\'e yazma izni verir; Medium bütünlüklü token bu denetimi geçemez. Kuyrukta önceden '
          f'bulunan {KUYRUK} girdi (08.12.2026; başka yazılımların) yalnız listelendi; deneme öncesi ve sonrası '
          'sayı aynı kaldı. **Yönetici olarak** (11.12.2026, High token) aynı çağrı başarılı oldu: kuyruk '
          f'{Y_ONCE} → {Y_SONRA} girdi, aracın girdisi gösterildi ve hemen geri alındı ({Y_SONRA} → {Y_ONCE}); diğer girdiler '
          'önce/sonra karşılaştırmasında birebir aynı kaldı.')
resim(o, os.path.join(GORSEL, 'ekran_kilitli.png'), 14.5)
alt_yazi(o, 'Şekil 3. Kilitli dosyalar sayfası (Demo modu): hata 32 ve Restart Manager\'ın bulduğu tutan process (PID, tür, exe yolu). '
            'Ekran görüntüsü ayrı bir çalıştırmadandır; PID her çalıştırmada değişir, eşleşme her seferinde aynı biçimde denetlenir.')

baslik2(o, '4.4 Diskte gerçekten kaplanan alan (B4)')
alt_yazi(o, f'Tablo 3. Demo klasöründe mantıksal boyut ve diskte kaplanan alan (küme 4.096 B, {A_TOP["Dosya"]} dosya)')
ah = alan[0]; ix = {k: ah.index(k) for k in ['Dosya', 'Tür', 'Mantıksal (B)', 'AllocationSize (B)', 'Diskte gerçek (B)', 'Naif tahmin (B)', 'Hard link sayısı']}
gr = {}
for r in alan[1:]:
    ad = r[ix['Dosya']]
    k = ('10 küçük metin (MFT içinde)' if ad.startswith('kucuk') else '5 × "küme + 1 bayt"' if ad.startswith('kume_arti') else
         'Seyrek dosya (64 MB)' if ad.startswith('seyrek') else 'NTFS sıkıştırılmış günlük' if ad.startswith('sikis') else
         'Hard link çifti (aynı veri)' if ad.startswith('hardlink') else None)
    if k is None: continue
    g = gr.setdefault(k, [0, 0, 0, 0]); g[0] += 1
    g[1] += int(r[ix['Mantıksal (B)']]); g[2] += int(r[ix['Diskte gerçek (B)']]); g[3] += int(r[ix['Naif tahmin (B)']])
alan_sat = [(k, tr(v[1], 0), tr(v[2], 0), tr(v[3], 0)) for k, v in gr.items()]
alan_sat.append(('TOPLAM (40 dosya)', tr(A_MANT, 0), tr(A_DISK, 0), tr(A_NAIF, 0)))
tablo(o, ['Dosya grubu', 'Mantıksal (B)', 'Diskte (B)', 'Naif tahmin (B)'], alan_sat, [3672, 1800, 1800, 1800], kalin_ilk=True, hizala=['L', 'R', 'R', 'R'])
yeni_p(o, f'Dosya boyutlarını toplamak {MB(A_MANT)} MB derken diskte kaplanan alan {MB(A_DISK)} MB\'tır '
          f'({tr(A_MANT / A_DISK, 1)} kat fark). MFT içindeki 10 dosya hiç küme almaz (naif tahmin her birine 4.096 B verir); "küme + 1 '
          'bayt" dosyası iki küme kaplar; seyrek dosya 64 MB olduğu hâlde diskte yer kaplamaz. Hard link\'te iki ad aynı veriyi '
          'gösterir (link sayısı 2): bir adı silmek yer açmaz. Sıkıştırılmış dosyanın diskte kapladığı alan, dosya iki kez '
          'üretildiğinde farklı çıktı (364.544 B ve 446.464 B); NTFS sıkıştırmayı 64 KB\'lık birimlerle yapar.')

baslik2(o, '4.5 İzin modeli ve OS karşılaştırması (C3, C4)')
yeni_p(o, 'Program asInvoker bildirimiyle Medium bütünlük düzeyinde ve UAC süzgeçli token ile açılır. Yönetici gereken üç iş '
          '(C:\\Windows\\Temp ve CBS taraması, MoveFileEx, kuyruktan geri alma) standart kullanıcıda hata 5 alır; Windows, nesnenin '
          'ACL\'ini token\'daki SID\'ler ve bütünlük etiketiyle karşılaştırır (Security Reference Monitor). UIPI, Medium bir '
          'process\'in High bir pencereye mesaj göndermesini engellediği için yükseltme yeni bir process (runas) ile yapılır; ret '
          'ERROR_CANCELLED (1223) verir. Aynı işlev ailesinin '
          'diğer işletim sistemlerindeki karşılığı Tablo 4 ve Şekil 4\'tedir [9]; tablonun sütunları ailenin öteki projelerine '
          'karşılık gelir. 065 (Linux), 066 (macOS) ve 067 (Android) aynı gün (17.12.2026) sunulduğu için karşılaştırma sunumda da yapılır.')
alt_yazi(o, 'Tablo 4. Aynı işlev ailesinin beş işletim sisteminde karşılığı')
os_sat = [
    ('Açık dosyayı silmek', 'Paylaşım kipi izin vermezse reddedilir (32)', 'unlink başarılı; veri son handle kapanınca boşalır', 'POSIX unlink (Linux gibi)', 'Uygulama başkasının dosyasına erişemez', 'Yalnız kendi sandbox kabı'),
    ('Kim tutuyor?', 'Restart Manager (RmGetList)', '/proc/*/fd, lsof', 'lsof', 'Root olmadan görülemez', 'Görülemez'),
    ('Çöp kutusu', '$Recycle.Bin\\<SID>, $R/$I', 'FreeDesktop Trash (files/, info/)', '~/.Trash', 'MediaProvider IS_TRASHED + sistem onay penceresi', 'Son Silinenler (Fotoğraflar)'),
    ('Alan ayrıntısı', 'Küme, sıkıştırma, seyrek, hard link, MFT içi', 'Blok, inode link sayısı', 'APFS anlık görüntü, klon, temizlenebilir alan', 'Önbellek kotası, sistem boşaltır', 'Temizlenebilir alan, sistem boşaltır'),
    ('Yetki modeli', 'ACL + UAC + bütünlük düzeyi', 'Unix izinleri, root, SELinux/AppArmor', 'SIP + Tam Disk Erişimi (TCC)', 'Uygulama başına UID + SELinux + FUSE', 'Sandbox + kullanıcı onayı (PhotoKit)'),
]
tablo(o, ['', 'Windows (064)', 'Linux (065)', 'macOS (066)', 'Android (067)', 'iOS (068)'], os_sat, [1272, 1640, 1640, 1520, 1500, 1500], kalin_ilk=True)
resim(o, os.path.join(GORSEL, 'sekil_os.png'), 14)
alt_yazi(o, 'Şekil 4. Kilitli dosya ve alan sorununun beş işletim sistemindeki mekanizması')

baslik2(o, '4.6 Hata altında deneme (dayanıklılık, C6)')
yeni_p(o, 'Otomatik testlerde (36/36 geçti): taramadan sonra **değişen** ya da **silinen** dosya taşınmaz; '
          '**iptal** edilen taramada bulunanlar ve ölçüm korunur; junction arkası, ".." kaçışı ve beyaz liste dışı '
          'yol reddedilir; kuru çalıştırmada hiçbir dosya taşınmaz; kilitli dosya taşınmaz ve gerçek nedeni bulunur. Gerçek '
          'çalıştırmada **yetkisiz** kalınca hata 5 alındı, kayda hiçbir şey yazılmadı. Altı kırılma kartının hepsi elle prova '
          'edildi (KIRILMA_TESTI.md): **tutan process öldürülünce** dosya taşındı; değişen/silinen dosya atlandı; iptalde '
          'bulunanlar korundu (09.12.2026); kutu 1 MB\'a düşürülünce Windows **kalıcı silmeyi sordu**, "Hayır" ile dosya '
          'yerinde kaldı; 16 MB\'lık sanal disk **doldurulunca** ölçüm yazımı ERROR_DISK_FULL (112) mesajıyla durdu, program '
          'çökmedi (11.12.2026). Provalar iki hata buldu ve düzeltildi: kutu dolu uyarısı iki kez soruluyordu; komut satırı disk '
          'dolu nedenini söylemiyordu. Sunumdan önce sistem geri yükleme noktası oluşturuldu.')
sil(41, 42)

# ============================================================ 5. GÖREV KARŞILAMA TABLOSU
gt = Table(el[49], d)
GOREV = [
    ('Çekirdek', 'Geçici dosya, önbellek ve günlükleri bul; önizle; onayla Geri Dönüşüm Kutusu\'na taşı; kazanılan alan, dosya sayısı, süre ve system call sayısı ölçülür; silinemeyen dosyayı tutan process gösterilir', 'Tamam', 'Tarama/, Silme/; Tablo 1–2; Şekil 2'),
    ('Büküm 1 (B1)', 'Açık tutulan dosyayı silmeyi dene; ERROR_SHARING_VIOLATION yakala', 'Tamam', 'KilitSondaci.cs; Bölüm 4.3; test'),
    ('Büküm 2 (B2)', 'Restart Manager ile tutan process\'i göster', 'Tamam', 'RestartManagerSorgu.cs; Şekil 3'),
    ('Büküm 3 (B3)', 'MoveFileEx ile silmeyi yeniden başlatmaya bırak, PendingFileRenameOperations\'ta göster', 'Tamam', 'YenidenBaslatmaSilici.cs; Bölüm 4.3: standartta hata 5, yöneticide kuyruğa eklendi ve geri alındı'),
    ('Büküm 4 (B4)', 'Mantıksal boyutu diskte kaplanan alanla karşılaştır (küme, NTFS sıkıştırması)', 'Tamam', 'AlanAnalizcisi.cs; Tablo 3'),
    ('Büküm 5 (B5)', 'Registry temizliği yapma ve nedenini açıkla', 'Tamam', 'Bölüm 3.3; Hakkında sekmesi'),
    ('Ölçüm ve kanıt', 'İki ölçülebilir büyüklük, en az 5 tekrar, karşılaştırma', 'Tamam', 'Tablo 1; Şekil 2; Olcumler/*.csv'),
    ('Dayanıklılık', 'Hata altında deneme', 'Tamam', 'Bölüm 4.6; 36 test; 6 kartın elle provası KIRILMA_TESTI.md'),
    ('C1', 'System call izi: en sık 10 çağrı ve API → kernel yolu (Process Monitor ya da WPR)', 'Tamam', 'Tablo 2 (uygulama içi sayaç); Bölüm 4.2 Process Monitor izi'),
    ('C2', 'User/kernel modu: CPU süresinin kernel payı, bağlam değişimi', 'Tamam', 'Tablo 1; SurecOlcer.cs'),
    ('C3', 'İzin modeli: UAC, bütünlük düzeyi, UIPI', 'Tamam', 'Bölüm 4.5; YetkiBilgisi.cs'),
    ('C4', 'OS karşılaştırması (şema ve tablo)', 'Tamam', 'Tablo 4; Şekil 4'),
    ('C5', 'Görünürlük ve rıza: gizli kip ve kendiliğinden başlama yok', 'Tamam', 'Bölüm 1; görünür KilitTutucu; log.txt'),
    ('C6', 'Kırılma testine hazırlık; sistem geri yükleme noktası', 'Tamam', 'KIRILMA_TESTI.md; geri yükleme noktası 11.12.2026'),
]
model = gt.rows[1]._tr
for x in gt.rows[1:]: gt._tbl.remove(x._tr)
for v in GOREV:
    tr_ = copy.deepcopy(model); gt._tbl.append(tr_)
    row = _Row(tr_, gt)
    for j, deger in enumerate(v): hucre_yaz(row.cells[j], deger)
o = el[47]
yeni_p(o, 'Görevler katalogdan (tanım, B1–B5, C1–C6) alınmıştır. Her satırın ölçüm ve prova kanıtı depodaki '
          'Olcumler/ klasöründedir.')
sil(47, 48)

# ============================================================ 6. SONUÇ
o = el[52]
yeni_p(o, 'Başarı ölçütlerinin dördü de karşılandı: hata 32 ve doğru PID, testlerde taşınmayan riskli '
          'dosyalar, 5 tekrarlı ölçümler, 72 bin dosyada donmayan arayüz. Bulgular: (1) işin %90\'dan fazlası kernel\'de geçer; (2) Geri Dönüşüm '
          'Kutusu\'na taşımak yer açmaz; (3) dosya boyutlarının toplamı gerçek kullanımı birkaç kat '
          'abartabilir (Tablo 3). '
          '**Eksikler:** soğuk önbellek (yeniden başlatma sonrası ilk tarama) ölçülmedi; Process Monitor izi elle alındı. '
          '**Sonraki adım:** ETW (WPR) ile otomatik system call izi.')
sil(52, 53)

# ============================================================ KAYNAKLAR
o = el[55]
for k in [
    '[1] A. Silberschatz, P. B. Galvin, G. Gagne, Operating System Concepts, 10. baskı, Wiley, 2018.',
    '[2] P. Yosifovich, A. Ionescu, M. E. Russinovich, D. A. Solomon, Windows Internals, Part 1, 7. baskı, Microsoft Press, 2017.',
    '[3] Microsoft Learn, "CreateFileW function (fileapi.h)" ve "Creating and Opening Files" (paylaşım kipleri).',
    '[4] Microsoft Learn, "Restart Manager" ve "RmGetList function (restartmanager.h)".',
    '[5] Microsoft Learn, "MoveFileExW function (winbase.h)" (MOVEFILE_DELAY_UNTIL_REBOOT).',
    '[6] Microsoft Learn, "IFileOperation interface (shobjidl_core.h)" ve "IFileOperationProgressSink".',
    '[7] Microsoft Learn, "GetFileInformationByHandleEx function", "FILE_STANDARD_INFO", "GetProcessTimes function", "Mandatory Integrity Control".',
    '[8] Microsoft Support, "Microsoft support policy for the use of registry cleaning utilities".',
    '[9] freedesktop.org, "Desktop Trash Specification".',
    '[10] Hazır kod kullanılmadı. Test kütüphanesi: xUnit 2.5.3 (NuGet). Esin: CCleaner, Windows Disk Temizleme ve Depolama Algısı (kod alınmadı).',
]:
    p = yeni_p(o, k); p.paragraph_format.space_after = Pt(3); p.alignment = WD_ALIGN_PARAGRAPH.LEFT
sil(55, 56)

# ============================================================ EK
o = el[59]
for x in ['Gereken: Windows 10/11 x64, .NET 8 SDK. Yönetici hakkı gerekmez. Proje kısa bir yolda olmalıdır (ör. C:\\BMU1301).']:
    yeni_p(o, x)
kod(o, ['dotnet build DiskTemizleyici.sln -c Release',
        'dotnet test  DiskTemizleyici.sln -c Release                 # 36 test',
        '.\\cikti\\Release\\DiskTemizleyici.exe                         # arayüz',
        '.\\cikti\\Release\\DiskTemizleyici.exe --tara --tekrar 5 | Out-Host   # Tablo 1, 2',
        '.\\cikti\\Release\\DiskTemizleyici.exe --karsilastir $env:TEMP --tekrar 5 | Out-Host   # Şekil 2a',
        '.\\cikti\\Release\\DiskTemizleyici.exe --tasima-olc --tekrar 5 | Out-Host  # Şekil 2b (yalnız demo)',
        '.\\cikti\\Release\\DiskTemizleyici.exe --alan | Out-Host                   # Tablo 3',
        '.\\cikti\\Release\\DiskTemizleyici.exe --bukum | Out-Host                  # B1–B5, Şekil 3'])
yeni_p(o, 'Ayrıntılı adımlar BENIOKU.md ve OLCUM_REHBERI.md dosyalarındadır.')
sil(59, 60)
o = el[62]
yeni_p(o, 'Kod, testler ve belgeler Claude (Anthropic) ile yazılmıştır. Ölçüm sayılarını yapay zekâ üretmemiştir; hepsi bu bilgisayarda '
          'programın kendisiyle alınmış ve CSV dosyalarından rapora aktarılmıştır.')
sil(62, 63)
ai = Table(el[64], d)
AI = [('Claude Code (Claude Opus 5.5)', 'DiskTemizleyici/, KilitTutucu/, Ortak/ (bütün C# kodu ve Türkçe açıklamalar)', 'Kodun yazılması', 'Derleme (0 hata, 0 uyarı); 36 xUnit testi; bu bilgisayarda gerçek çalıştırma ve ekran görüntüleri'),
      ('Claude Code (Claude Opus 5.5)', 'DiskTemizleyici.Tests/', 'Test senaryoları', 'dotnet test: 36/36 geçti; testler geçici klasörde çalışır'),
      ('Claude Code (Claude Opus 5.5)', 'BENIOKU, OLCUM_REHBERI, SAVUNMA_NOTLARI, DEMO_SENARYOSU, KIRILMA_TESTI; bu rapor; sunum', 'Metin, şekil ve tablo taslağı', 'Her sayı Olcumler/*.csv dosyalarından betikle okundu; metin öğrenci tarafından okunup kontrol edildi'),
      ('— (yapay zekâ değil)', 'Olcumler/*.csv, *.json, *.txt', 'Ölçüm verisi', 'Program bu bilgisayarda üretti; komutlar Ek\'te')]
model = ai.rows[1]._tr
for x in ai.rows[1:]: ai._tbl.remove(x._tr)
for v in AI:
    tr_ = copy.deepcopy(model); ai._tbl.append(tr_)
    row = _Row(tr_, ai)
    for j, deger in enumerate(v): hucre_yaz(row.cells[j], deger)

# ============================================================ yönergeleri sil
sil(19, 21, 24, 26, 33, 34)   # PÇ yönergesi, P6–P10 gri notu, "Şablon nasıl kullanılır" kutusu, Özet ve Tasarım yönergeleri
for i in (45, 50):                               # Tablo 1 ve görev tablosu sonrasındaki boş paragraflar
    pass
# Kalan bütün "Yonerge" stilli paragrafları da güvence için sil
for p in list(d.paragraphs):
    st_ = p._p.find(qn('w:pPr'))
    sid = st_.find(qn('w:pStyle')).get(qn('w:val')) if st_ is not None and st_.find(qn('w:pStyle')) is not None else ''
    if sid == 'Yonerge': p._p.getparent().remove(p._p)

# Köşeli parantezli yer tutucu kaldı mı? (Depo hariç)
kalan = [p.text for p in d.paragraphs if re.search(r'\[(…|ör\.|gg\.|Adı|Öğrenci|No ·|Proje|Mimari|Ölçüm|Sistemin)', p.text)]
for t in d.tables:
    for row in t.rows:
        for c in row.cells:
            if re.search(r'\[(…|ör\.|gg\.|Adı|Öğrenci|Tamam ·|Gösterilecek|Hata alt|Her zorunlu|İki ölç)', c.text): kalan.append(c.text)
print('Kalan yer tutucu:', kalan)
d.core_properties.author = 'Nazar Eylül Sayında'
d.core_properties.title = 'BMU1301 Dönem Projesi Raporu — No 064 Disk Temizleyici'
d.save(CIKTI)
print('Yazıldı:', CIKTI)
print('Kaynak dosyalar:', f_tara, f_api, f_kar, f_tas, f_alan, os.path.basename(f_bk))

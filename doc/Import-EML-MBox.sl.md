# 📥 Uvozno pošte v spletnem uporabniškem vmesniku (EML / MBox) {#importing-mail-in-the-web-ui-eml-mbox}

[← Nazaj na indeks dokumentacije](index.md)

## 📋 Pregled {#overview}

Poleg [vmesnika v ukazovalniku](CLI.md) in [uvoza računov s CSV datotekami](Account-Import.md) lahko Mail Archiver uvozi obstoječi arhiv pošte **preko spletnega vmesnika**. Na voljo sta dve obrazci za nalaganje:

| Obrazec | Sprejemati lahko datoteke | Rezultat |
|---------|---------------------------|-----------|
| **Import MBox** | `.mbox`, `.mbx` | Vsako sporočilo v datoteki je uvoženo v **eno** izbrano mapo |
| **Import EML** | `.zip`, ki vsebuje `.eml` datoteke | **Struktura map v ZIP datoteki** določa, kam vsako sporočilo pristane |

Oba obrazca arhivirata sporočila v obstoječi račun Mail Archiver, oba delujeta kot **poslove v ozadju** in oba **samodejno preskočijo ponavljajoče se vsebine** — dvakratni uvoz iste datoteke ne ustvari druge kopije.

> 💡 **Nasvet**: Če je vaš arhiv že na strežniku kot datoteka, raje uporabite [CLI](CLI.md). S tem se izognete brskalnišnemu nalaganju in je boljša izbira za arhive večji od nekaj gigabajtov.

## 🧭 Dostop {#access}

1. V glavnem meniju odprite **Mail Accounts**.
2. Nad seznamom računov uporabite spustni seznam **Import** in izberite **Import MBox** ali **Import EML**.

Obrazce lahko uporabljajo **upravitelji** (vsi računi) in **upravitelji samega računa** (računi, dodeljeni njim); poglejte [User Management](UserManagement.md#-user-account-permissions). Na voljo so le **aktivni** računi kot cilji uvoza — onemogočenega računa ni mogoče izbrati.

## 📨 Import MBox {#import-mbox}

MBox je format, ki ga večina odjemalcev pošte uporablja za izvožene mape in za varnostne kopije v slogu `mbox`.

| Polje | Pomen |
|-------|-------|
| **MBox File** | Datoteka `.mbox` / `.mbx`, ki jo boste naložili |
| **Target Account** | Račun Mail Archiver, ki prejme sporočila |
| **Target Folder** | Mapa, v katero so sporočila uvožena. Izberite eno iz obstoječega seznama map računa ali vnesite novo ime — mapa, ki še ne obstaja, se med uvozom **samodejno ustvari**. Privzeto je `INBOX`. |

Vsa sporočila v datoteki bodo uvožena v to eno ciljno mapo. Sama datoteka MBox ne vsebuje informacij o mapah, zato struktura originalne poštne ladje ni rekonstruirana — če to potrebujete, uporabite pot EML/ZIP.

## 🗂️ Import EML {#import-eml}

Uvoz EML pričakuje **ZIP arhiv**, katerega vsebine so `.eml` datoteke.

- `.eml` datoteke v **korenini** ZIP datoteke bodo uvožene v `INBOX`.
- `.eml` datoteke v **podmapi** bodo uvožene v mapo z **isto imenom** kot ta podmapa.

Torej, če je ZIP urejen takole:

```
mailbox.zip
├── 2024-invoice.eml            → INBOX
├── Archive/
│   └── old-message.eml         → Archive
└── Projects/
    └── 2026/
        └── kickoff.eml         → Projects/2026
```

mapno drevo se obnovi skupaj s sporočili. Posamezne `.eml` datoteke lahko naložite tako, da jih najprej zapakirate v ZIP (`zip emails.zip *.eml`).

## ⚙️ Skupno vedenje {#shared-behaviour}

Oba obrazca se ob pritisku na **Start Import** obravnavata na enak način:

- **나 omejitev velikosti datoteke** — konfigurirana z `Upload__MaxFileSizeGB` (privzeto **10 GB**). Obrazec ob izbiri datoteke prikazuje trenutno omejitev.
- **Obdelava v ozadju** — nalog se doda v vrstico; ni vam treba imeti odprtega brskalnika.
- **Obravnava ponovitev** — sporočila, ki so že v arhivu, se preskočijo in se štejejo posebej. Ponovitev se preverijo glede na glavo `Message-ID`, zadevo in datum pošiljanja (znotraj enega dneva).
- **Napačni vnes** — nečitljive datoteke se preskočijo posamezno in o njihih napakah se obvesti na strani s statusi namesto prekinitve celotnega uvoza.
- **Napredek** — neposredno odpelje v stran s statusom naloge, ki prikazuje ID naloge, ime datoteke, velikost datoteke, status, število obdelanih/skupnih sporočil in trenutno število. Isto naloga se pojavi tudi na strani [Jobs](BackgroundJobs.md).
- **Prekinitev** — trtejo uvoz lahko prekinete na njegovi strani s statusi. Sporočila, ki so bila uvožena do te točke, ostanejo v arhivu.
- **Zapisnik revizije** — uvoz se zapiše v [access log](Logs.md), po tem pa se osvezi vrednost shranjenosti na posamezen račun (glejte [Per-Account Storage](AccountStorage.md)).

### Statusi naloge {#job-statuses}

`Queued` → `Running` → `Completed` / `Failed` / `Cancelled`

Končana naloga poroča, koliko sporočil je bilo uvoženih, koliko jih je bilo neuspešnih in koliko jih je bilo preskočenih kot ponovitve — na primer:
*"1420 uvoženih, 3 neuspešnih, 87 ponovitev"*. Ob uspešnem uvozu se naložena datoteka izbriše s strežnika; neuspešni vဝင်i se obdržijo do konca naloge, da lahko vidite, kaj je bilo zavrnjeno.

## ⚠️ Na kaj morate biti pozorni {#things-to-watch-out-for}

- **Napačen tip datoteke** — nalog bo zavrnjen, razen če je razširitev ena izmed `.mbox`, `.eml` ali `.zip`. Izbiralnik obrazca EML sprejema le `.zip`, izbiralnik obrazca MBox pa le `.mbox` in `.mbx`.
- **"0 uvoženih, N ponovitev"** — to ni napaka. Sporočila so že v arhivu, najverjetneje iz predhodnega uvoza ali sinhronizacije istega izvora.
- **Zelo veliki arhiivi** — datoteka MBox se bere sporočilo po sporočilu, zato datoteka večji od nekaj gigabajtov traja nekaj časa tudi v ozadju. Spremljajte napredek na strani s statusi namesto ponovnega nalaganja.
- **Prostor na disku** — naložena datoteka se začasno shrani na strežniku in potrebuje prostor poleg vaše baze arhiva.
- **Imena map s posebnimi znaki** — imena map so prevzeta iz poti v ZIP datoteki ali vašega unosa; po uvozu preverite seznam map računa, če ste uporabili nenavadne znake.

## 🔗 Sorodna dokumentacija {#related-documentation}

- [CLI commands](CLI.md) — uvoz iz montiranega direktorija
- [Account Import (CSV)](Account-Import.md) — dodajanje številnih računov hkrati
- [Background Jobs](BackgroundJobs.md) — spremljanje in preklicovanje nalog uvoza
- [Exporting a Mail Account](Export-Account.md) — obratna smeri
- [Setup and Parameters](Setup.md) — nastavitve `Upload__*`

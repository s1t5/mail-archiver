# 📥 Uvozi pošte v spletnem uporabniškem vmesniku (EML / MBox) {#importing-mail-in-the-web-ui-eml-mbox}

[← Nazaj na indeks dokumentacije](index.md)

## 📋 Pregled {#overview}

Poleg [vmesnika z zvočnimi ukazi](CLI.md) in [uvoza računov iz datotek CSV](Account-Import.md) lahko Mail Archiver uvozi obstoječi arhiv pošte **preko spletnega vmesnika**. Na voljo sta dve obliki nalega:

| Oblika | Sprejeman datoteka | Rezultat |
|------|---------------|--------|
| **Import MBox** | `.mbox`, `.mbx` | Vsaka sporočilo v datoteki se uvozi v **eno** izbrano mapo |
| **Import EML** | `.zip`, ki vsebuje `.eml` datoteke | **Struktura map v ZIP datoteki** določa, kam vsako sporočilo pristane |

Obe obliki arhivirata sporočila v obstoječi Mail Archiver račun, obe delujeta kot **ozadinske naloge** in obe **samodejno preskočijo duplikate** — dvakratni uvoz iste datoteke ne ustvari druge kopije.

> 💡 **Nasvet**: Če je vaš arhiv že na strežniku kot datoteka, uporabite raje [CLI](CLI.md). To izogne nalaganju prek brskalnika in je boljša izbira za arhive večji od več gigabajtov.

## 🧭 Dostop {#access}

1. V glavnem meniju odprite **Mail Accounts**.
2. Nad seznamom računov uporabite spustni meni **Import** in izberite **Import MBox** ali **Import EML**.

Oblici so na voljo **administratorjem** (za vse račune) in **upravljavcem samih sebe** (za račune, ki so jim dodeljeni); glejte [User Management](UserManagement.md#-user-account-permissions). Kot cilje uvoza so na voljo le **aktivni** računi — onemogočenega računa ni mogoče izbrati.

## 📨 Import MBox {#import-mbox}

MBox je format, ki ga večina e-poštnih odjemalcev uporablja za izvožene mape in za varnostne kopije v slogu `mbox`.

| Polje | Pomen |
|-------|---------|
| **MBox File** | `.mbox` / `.mbx` datoteka za nalaganje |
| **Target Account** | Mail Archiver račun, ki prejme sporočila |
| **Target Folder** | Mappa, v katero se sporočila uvožejo. Izberite eno iz obstoječega seznama map računa ali vpišite novo ime — mapa, ki še ne obstaja, se med uvozom **samodejno ustvari**. Privzeto je `INBOX`. |

Vsa sporočila v datoteki se uvožejo v to eno ciljno mapo. Sam MBox 파일 ne vsebuje informacij o mapah, zato se struktura izvorne poštne ladje ne rekonstruira — če to potrebujete, uporabite pot EML/ZIP.

## 🗂️ Import EML {#import-eml}

Uvoz EML pričakuje **ZIP arhiv**, katere vsebine so `.eml` datoteke.

- `.eml` datoteke v **korenini** ZIP datoteke se uvože v `INBOX`.
- `.eml` datoteke v **podmapi** se uvože v mapo z **isto** imenom kot ta podmapa.

Torej ZIP, urejen takole:

```
mailbox.zip
├── 2024-invoice.eml            → INBOX
├── Archive/
│   └── old-message.eml         → Archive
└── Projects/
    └── 2026/
        └── kickoff.eml         → Projects/2026
```

obnovi drevo map skupaj s sporočili. Posameznih `.eml` datotek lahko uvozite tako, da jih najprej zapakirate v ZIP (`zip emails.zip *.eml`).

## ⚙️ Skupno vedenje {#shared-behaviour}

Oba oblika se ob istem načinu obravnavata, ko pritisnete **Start Import**:

- **나me limit datotek** — konfiguriran z `Upload__MaxFileSizeGB` (privzeto **10 GB**). Oblika ob izbiri datoteke prikaže trenutni limit.
- **Obdelava v ozadju** — nalaganje se doda v vrstico kot naloga; ni vam treba imeti odprtega brskalnika.
- **Obdelava duplikata** — sporočila, ki so že v arhivu, se preskočijo in štejejo posebej. Duplikati se ugotovijo glede na metriko `Message-ID`, zadevo in datum pošiljanja (v okviru enega dneva). Če nobena od prihodnjih sporočil ali arhiviranih kopij nima uporabne `Message-ID`, uvoznik primerja tudi pošiljatelja, prejemnike, zadevo in čas pošiljanja v okviru dveh sekund. Dva prava, a različna Message-ID se vedno obravnavata kot dve različni e-pošti.
- **Napačni vnos** — nečitljive datoteke se posamezno preskočijo in o njih se poročajo na strani s statusom, namesto da bi prekinili celoten uvoz.
- **Napredovanje** — neposredno ste preusmerjeni na stran s statusom naloge, ki prikazuje ID naloge, ime datoteke, velikost datoteke, status, število obdelanih/skupno število sporočil in tekoče števec. Ista naloga se pojavi tudi na strani [Jobs](BackgroundJobs.md).
- **Prekinjanje** — tekoči uvoz lahko prekličete na njegovi strani s statusom. Sporočila, uvožena do tiste točke, ostanejo v arhivu.
- **Revizijska sled** — uvoz se zapiše v [access log](Logs.md), po tem pa se osveži vrednost shrambe na račun (glejte [Per-Account Storage](AccountStorage.md)).

### Statusi nalog {#job-statuses}

`Queued` → `Running` → `Completed` / `Failed` / `Cancelled`

Končana naloga poročila, koliko sporočil je bilo uvoženih, koliko jih je bilo neuspešnih in koliko jih je bilo preskočenih kot duplikati — na primer:
*"1420 uvoženih, 3 neuspešnih, 87 duplikatov"*. Ob uspešnem uvozu se naložena datoteka izbriše s strežnika; neuspešni vnosi se obdržijo do konca življenjske dobe naloge, da lahko vidite, kaj je bilo zavrnjeno.

## ⚠️ Na kaj morate biti pozorni {#things-to-watch-out-for}

- **Napačna vrsta datoteke** — nalaganje bo zavrnjeno, razen če je razširitev ena izmed `.mbox`, `.eml` ali `.zip`. Izbirnik za EML obliko sprejema le `.zip`, za MBox obliko pa le `.mbox` in `.mbx`.
- **"0 uvoženih, N duplikatov"** — to ni napaka. Sporočila so že v arhivu, najverjetneje zaradi predhodnega uvoza ali sinhronizacije istega vira.
- **Zelo veliki arhivi** — datoteka MBox se bere sporočilo po sporočilu, zato velikostni arhiv v več gigabajtov vzame nekaj časa tudi v ozadju. Spremljajte napredovanje na strani s statusom namesto ponovnega nalaganja.
- **Prostor na disku** — naložena datoteka se začasno shrani na strežniku in potrebuje prostor poleg vaše baze podatkov arhiva.
- **Imena map s posebnimi znaki** — imena map so prevzeta iz poti ZIP datoteke ali vašega unosa; po uvozu preverite seznam map računa, če ste uporabili neobične znake.

## 🔗 Sorodna dokumentacija {#related-documentation}

- [CLI commands](CLI.md) — uvoz iz montiranega direktorija
- [Account Import (CSV)](Account-Import.md) — dodajanje več računov hkrati
- [Background Jobs](BackgroundJobs.md) — spremljanje in prekinjanje nalog uvoza
- [Exporting a Mail Account](Export-Account.md) — obratna smer
- [Setup and Parameters](Setup.md) — nastavitve `Upload__*`

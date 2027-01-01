# MCP strežnik (Model Context Protocol) {#mcp-server-model-context-protocol}

Mail Archiver priloži neobvezen **MCP (Model Context Protocol) strežnik**, ki razpoloaga arhivirano pošto AI agentom prek Streamable HTTP prenosa. Zrcali neobdeljeno [REST API](API.md): isti podatki, isti model dovoljenj na uporabnika, enaka beleženja dostopa — le da so zapakirani kot MCP orodja namesto REST končnic, tako da jih lahko LLM agent neposredno odkrije in uporabi.

Namen je omogočiti AI agentu delo z arhivirano pošto **brez izpostavljanja poveril za dostop do poštnega predala ali komunikacije s ponudnikom pošte.** Omejen API ključ na uporabnika je sposobnost *uporabe arhive*, ne pa poveril za *predstavljanje poštnega predala* — deduje le dovoljenja poštnega predala svojega lastnika, lahko se ga takoj prekliče brez poseganja v osnovni račun pošte in se vsak klic zabeleži v dnevnik dostopa.

> ⚠️ **MCP strežnik je privzeto onemogočen.** V konfiguraciji ga je treba izrecno omogočiti (poglejte [Omogočanje MCP strežnika](#enabling-the-mcp-server)). Ko je onemogočen, končnica `/mcp` vrne `404 Not Found`.

MCP strežnik je **zasnovan kot strežnik samo za branje** za arhiv: razpoložljiva orodja za seznam računov, seznam map, iskanje sporočil, branje sporočila in prenos priloge. Nikoli ne ustvarja, ne spreminja in ne briše arhiviranih podatkov. Edina izjema je neobvezno orodje za zapis `create_draft`, ki ga omejuje `Mcp:AllowDraftCreation` (privzeto izklopljeno), ki shrani novo osnutek v mapo osnutkov v živem poštnem predalu in ničesar ne pošlje.

## Kaj lahko AI agent naredi s Mail Archiver MCP {#what-an-ai-agent-can-do-with-the-mail-archiver-mcp}

Z enim omejenim API ključem dobi agent celoten arhiv kot nabor
odkritih orodij, brez gesla za poštnো sanduk, brez dostopa do IMAP ali Graph, brez
posebnega integracijskega kode. Tipična opravila, od začetka do konca:

| Opravilo | Delovni proces agenta |
| --- | --- |
| Najdi karkoli | `list_accounts` nato `search_emails` po celotnem besedilu, časovnem obdobju, računu, mapi ali smeri, nato `get_email` za celotno vsebino. |
| Odgovarja na vprašanja o pošti | Iskanje, branje zadetkov in povzetek iz arhiviranega besedila in HTML teles, s pripadajočimi pošiljatelji, prejemniki in datumi. |
| Sledenje računom in opomnikom | Skaniranje za račune, opomnike in obvestila o plačilu, izvlekanje datuma dospelo in zneskov ter prenos v sistem za kalendar ali naloge. |
| Sledenje dogorodkom | Skaniranje za potrditve dogodkov, izvlekanje datuma in časa ter ustvarjanje vpisov v kalendar z opomniki. |
| Delo z prilogami | `get_email` navaja metapodatke priloge, `get_attachment` vrne bajte kot base64, na primer za branje PDF računa ali vabila za kalendar. |
| Forenzika in preverjanje zaupanja | `get_email_eml` ponovno sestavi sporočilo iz arhiviranih polj, `get_email_raw` vrne shranjeno originalno sporočilo točno tako, kot je bilo prejeto, da se preverja DKIM, SPF in ARC. |
| Osnovanje odgovora | `list_folders` za identifikacijo mape z osnutki, `get_email` za original, nato `create_draft` shrani osnutek odgovora v niteli v žive pošto, da ga človek pregleda in pošlje. Č NOTHING ni pošilja samodejno. |
| Revizija dela agenta | Vsak klic je zapisan v dnevnik dostopa z uporabniškim imenom lastnika, vidno na strani Logs poleg aktivnosti REST in web-UI. |

Kratek povzetek: arhiv ostaja edini vir resnice, agent ga bere
preko orodij namesto odpiranja poštnega sandaka, in edina stvar, ki jo lahko
sploh zapiše nazaj, je osnutek, ki ga mora človek še vedno poslati.

## Kazalo vsebine {#table-of-contents}

- [Kaj lahko AI agent naredi z Mail Archiver MCP](#what-an-ai-agent-can-do-with-the-mail-archiver-mcp)
- [Omogočanje MCP strežnika](#enabling-the-mcp-server)
- [Avtentikacija](#authentication)
- [Transport in endpoint](#transport-and-endpoint)
- [Orodja](#tools)
  - [list_accounts](#list_accounts)
  - [list_folders](#list_folders)
  - [search_emails](#search_emails)
  - [get_email](#get_email)
  - [get_attachment](#get_attachment)
  - [get_email_eml](#get_email_eml)
  - [get_email_raw](#get_email_raw)
  - [create_draft](#create_draft)
- [Omejitev hitrosti](#rate-limiting)
- [Dnevnik dostopa](#access-logging)
- [Povezovanje agenta](#connecting-an-agent)
- [Varnostni navodila za izpostavljenost internetu](#security-guidance-for-internet-exposure)

## Omogočanje MCP strežnika {#enabling-the-mcp-server}

MCP strežnik je konfiguriran v razdelku `Mcp` v `appsettings.json` (ali prek ustreznih okoljskih spremenljivk, npr. `Mcp__Enabled=true`):

```json
"Mcp": {
  "Enabled": false,
  "AllowAttachmentDownloads": true,
  "DefaultPageSize": 20,
  "MaxResults": 100,
  "MaxAttachmentBytes": 10000000,
  "AllowMessageDownloads": true,
  "MaxMessageBytes": 10000000,
  "AllowDraftCreation": false,
  "MaxDraftBytes": 10000000,
  "RateLimitPerMinute": 120
}
```

| Nastavitev | Z умолчанию | Opis |
| --- | --- | --- |
| `Enabled` | `false` | Glavno stikalo. Ko je `false`, `/mcp` krogališče vrne `404`. |
| `AllowAttachmentDownloads` | `true` | Ko je `false`, `get_attachment` namesto bajt prilog vrne napako. Metapodatki o prilogah jih še vedno vrne `get_email`. |
| `DefaultPageSize` | `20` | Velikost strani, ki jo uporablja `search_emails`, ko klicatelj izpusti `pageSize`. |
| `MaxResults` | `100` | Zgornja meja za velikost strani `search_emails`; večje vrednosti bodo omejene. |
| `MaxAttachmentBytes` | `10000000` | Maksimalna velikost priloge (v bajtih), ki jo bo `get_attachment` vrnil neposredno kot base64; večje priloge bodo zavrnjene. |
| `AllowMessageDownloads` | `true` | Ko je `false`, `get_email_eml` in `get_email_raw` namesto sporočila vrneta napako. Celotno sporočilo vsebuje svoje priloge, zato morata biti **tako** to stikalo kot `AllowAttachmentDownloads` nastavljena na `true`; izklop bilo katerega od obeh onemogoči oba orodja. |
| `MaxMessageBytes` | `10000000` | Maksimalna velikost sporočila (v bajtih), ki jo bosta `get_email_eml` in `get_email_raw` vrnila neposredno; večja sporočila bodo zavržena. |
| `AllowDraftCreation` | `false` | Glavno stikalo za orodje za zapis `create_draft`. Privzeto izključeno: osnutki pristanejo v živem poštanskem predavcu, ne v arhivu. |
| `MaxDraftBytes` | `10000000` | Zgornja meja telesa, ki ga sprejme `create_draft`; večja telesa bodo zavržena. |
| `RateLimitPerMinute` | `120` | Budžet zahtevov v fiksnem oknu na ključ API na minuto (poglejte [Rate limiting](#rate-limiting)). |

## Avtentikacija {#authentication}

MCP strežnik se avtentikira z **istimi API ključi po uporabniku kot REST API**, ki jih pošlje kot bearer token:

```
Authorization: Bearer ma_<43 url-safe base64 characters>
```

API ključi se ustvarjajo in upravljajo v spletnem vmesniku pod **API Keys**. Ključ dedišči točne dovoljenja uporabnika, ki ga je lastnik (upravnik vidi vse račune; omejen uporabnik vidi le svoje dodeljene račune). Ključi lahko potečejo ali se prekličejo neodvisno od pripadajočih e-poštnih računov. Za celoten življenjski cikel ključev in model dovoljenj si oglejte [oddelek za avtentikacijo REST API](API.md#authentication) — MCP ključi niso ločen skladišč za凭证 (credential store).

Ko je MCP strežnik onemogočen ali pa ni posredovan nobene/neveljavne bearerga tokena, končnica vrne ustrezno `404` / `401` (nikoli ne preusmerja na stran za prijavo).

## Transport in endpoint {#transport-and-endpoint}

MCP strežnik uporablja prenos **Streamable HTTP** in je nameščen na:

```
POST /mcp
```

Deluje v **stateless** načinu (ena JSON-RPC zahteva na en HTTP zahtev), kar je priporočeni način za strežnike, ki ne potrebujejo zahtev od strežnika do klijenta, kot sta sampling ali elicitation. Orodja se odkrivajo prek standardne MCP `tools/list` zahteve in se kličejo prek `tools/call`.

## Orodja {#tools}

### list_accounts {#list_accounts}

Navaja e-poštne račune, ki jih trenutni API ključ lahko dostopa. Vrne
`id`, `name`, `emailAddress`, `provider`, `isEnabled` in `lastSync`.

**Parametri:** none.

**Rezultat:** array objektov računov. Uporabite vrnjeno `id` s `list_folders`
in `search_emails`.

### list_folders {#list_folders}

Navaja drevo map enega e-poštnega računa s številom e-poštnih sporočil po vsaki mapi.

**Parametri:**

| Ime | Tip | Obvezen | Opis |
| --- | --- | --- | --- |
| `accountId` | integer | da | ID e-poštnega računa (iz `list_accounts`). |

**Rezultat:** array objektov map, od katerih ima vsak `name`, `fullPath`, `totalCount`,
`level` in rekurzivno `children`. Če račun ne obstaja ali ključ za njega ni avtoriziran, vrne prazno seznam.

### search_emails {#search_emails}

Išči arhivirane e-poštne sporočile z uporabo poiskalnega po besedilu, časovnega intervala, računa, mapi in smeri.

**Parametri:**

| Ime | Tip | Obvezno | Opis |
| --- | --- | --- | --- |
| `q` | string | ne | Poiskalni niz po besedilu (tema, telo, od/do). |
| `from` | string (ISO-8601) | ne | Filter za datum/čas v UTC za pošiljanje na ali po tem datumu. |
| `to` | string (ISO-8601) | ne | Filter za datum/čas v UTC za pošiljanje na ali pred tem datumom. |
| `accountId` | integer | ne | Omejitev na en ID e-poštnega računa. |
| `folder` | string | ne | Omejitev na polno pot za eno mapo (npr. `INBOX`). |
| `direction` | string | ne | `incoming` ali `outgoing`. |
| `page` | integer | ne | Številka strani, ki se začne s 1 (osnovna vrednost `1`). |
| `pageSize` | integer | ne | Velikost strani; omejeno na `[1, MaxResults]`. `0` uporablja `DefaultPageSize`. |
| `sortBy` | string | ne | `sentdate` (osnovna vrednost), `receiveddate`, `subject`, `from`, `to`. |
| `sortOrder` | string | ne | `asc` ali `desc` (osnovna vrednost `desc`). |

**Rezultat:** stran object z `items` (niz povzetekov e-poštnih sporočil), `page`,
`pageSize`, `totalItems`, `totalPages`. Vsak povzetek vsebuje `id`, `accountId`,
`subject`, `from`, `to`, `sentDate`, `isOutgoing`, `hasAttachments` in
`folderName`. Za celotno telo in seznam priloges pošljite vrnjeni `id` v `get_email`.

### get_email {#get_email}

Pridobi celotno vsebino enega arhiviranega e-poštnega sporočila.

**Parametri:**

| Ime | Tip | Obvezno | Opis |
| --- | --- | --- | --- |
| `id` | integer | yes | ID arhiviranega e-poštnega sporočila (iz `search_emails`). |

**Rezultat:** en e-poštni objekt z vsemi povzetnimi polji plus `cc`, `bcc`,
`receivedDate`, `messageId`, `textBody`, `htmlBody` in `attachments` (niz `{ id, fileName, contentType, size }`) in `hasRawMessage` (ali lahko
`get_email_raw` vrne original). Vrne `null`, če e-poštno sporočilo ne obstaja
ali če ključ ni avtoriziran za njegov račun.

### get_attachment {#get_attachment}

Prenese eno prilogo e-pošte kot base64 blob.

**Parameterji:**

| Ime | Tip | Obvezno | Opis |
| --- | --- | --- | --- |
| `id` | integer | yes | Arhivirana ID e-pošte, ki ji pripada priloga. |
| `attachmentId` | integer | yes | ID priloge (iz `attachments` za `get_email`). |

**Rezultat:** objekt z `id`, `emailId`, `fileName`, `contentType`, `size`
in `base64Data` (raw bajti priloge, kodirani v base64). Orodje vrne
napako, ko je `Mcp:AllowAttachmentDownloads=false`, ko priloga presega
`Mcp:MaxAttachmentBytes`, ali ko ključ ni avtoriziran za račun e-pošte.

### get_email_eml {#get_email_eml}

Vrne email kot celotno sporočilo RFC 5322 (`.eml`), zgrajeno iz
arhiviranih polj: shranjenih glavič (`Received`, `Authentication-Results`,
`X-Spam-*`, …), telesa in prilog. Deluje za vsak arhiviran e-poštni zapis, vendar
rezultat ni bajtovno identičen z prej 받은im sporočilem, zato DKIM podpisi
ne bodo ovirljeni — za to uporabite [`get_email_raw`](#get_email_raw). Zrcali tudi `GET /api/v1/emails/{id}/eml`.

**Parameterji:**

| Ime | Tip | Obvezno | Opis |
| --- | --- | --- | --- |
| `id` | integer | da | ID arhiviranega e-poštnega zapisa (iz `search_emails`). |

**Rezultat:** objekt z `emailId`, `kind` (`eml`), `source` (`null`),
`sha256`, `size`, `encoding` in `content`. `content` je besedilo sporočila, ko je
`encoding` `utf-8`, in besedilo sporočila v formatu base64, ko je `encoding`
`base64` (za sporočila, ki niso velidna UTF-8, tako da ni noben bajt spremenjen). Orodje
vrne napako, ko je `Mcp:AllowMessageDownloads=false`, ko je sporočilo
večje od `Mcp:MaxMessageBytes`, ali ko ključ ni avtoriziran za
račun e-pošte.

### get_email_raw {#get_email_raw}

Vrne izvirno sporočilo točno tako, kot je bilo prejeto, za analizo nezaželene pošte, preverjanje DKIM/SPF/ARC ali forenziko. Na voljo je le, če je bilo izvirno sporočilo shranjeno ob архівiranju (`RawMessages:Enabled`, poglejte
[Original Message Storage Settings](Setup.md#-original-message-storage-settings));
`get_email` ga poroča kot `hasRawMessage`. Zrcali
`GET /api/v1/emails/{id}/raw`.

**Parametri:**

| Ime | Tip | Obvezno | Opis |
| --- | --- | --- | --- |
| `id` | integer | da | Arhiviran id e-pošte (iz `search_emails`). |

**Rezultat:** isti objekt kot `get_email_eml` s `kind` `raw`, kjer je `source`
nastavljen tako, kot je bilo izvirno sporočilo zajeto (`imap`, `graph`, `eml-file` — natančne kopije —
ali `serialized`, ponovno zapisano s parsirnikom, kjer so končnice vrstic normalizirane na CRLF)
in `sha256` kontrolna vrednost, zabeležena ob архівiranju. Vrne iste napake kot
`get_email_eml`, napako pa vrne, če za e-pošto ni shranjeno izvirnega sporočila.

Bajti se berejo od kjer koli so bili shranjeni — iz baze podatkov ali datoteke,
odvisno od `RawMessages:Storage` ob архівiranju (poglejte
[Storage backend](RawMessages.md#storage-backend)). S
`RawMessages:FileSystem:VerifyChecksumOnRead` (privzeto `true`) se datoteka ponovno izračuna (re-hashed) pred vrnitvijo; sporočilo, katere vsebina ne ustreza več
zabeleženi kontrolni vrednosti, bo zavrnjeno z napako namesto vrnitve.

### create_draft {#create_draft}

Ustvari osnutek sporočila v mapi osnutkov (drafts) v živem poštanskem predavku. To je edino orodje za zapisovanje. Nikoli ne pošlje pošte: osnutek čaka v predavku, da ga človek pregleda, uredi in pošlje.

Delovni proces za agenta, ki odgovarja na arhivirano pošto:

1. Pokličite `list_accounts`, da najdete račun.
2. Pokličite `list_folders` za ta račun in izberite mapo, označeno kot drafts (standardna mapa za osnutke, IMAP special-use `\Drafts` ali ime, kot je `Drafts` / `Entwürfe`). Nikoli ne izberite `INBOX` ali mape poslanih sporočil.
3. Pokličite `get_email` za prvotno pošto.
4. Sestavite odgovor in pokličite `create_draft` z izbrano mapo osnutkov.

Strežnik ponovno preveri predlagano mapo glede na seznam živih map in zavrne mape, ki niso osnutki, s seznamom kandidatov. Pri `originalEmailId` je zadeva privzeto `Re: <original subject>`, `In-Reply-To` / `References` pa kazujeta na prvotno sporočilo. Osnutek je dodan z zastavico draft na IMAP (`AppendAsync` z `MessageFlags.Draft`) in ustvarjen z `IsDraft=true` na Microsoft Graph. Mapa osnutkov se nikoli ne ustvari samodejno; če nobena ne obstaja, povzročitev vrne napako s seznamom kandidatov. Osnutki, ustvarjeni na ta način, se ob naslednjem sinhroniziranju lahko ponovno sinhronizirajo v arhiv, razen če je mapa izključena.

**Parameters:**

| Name | Type | Required | Description |
| --- | --- | --- | --- |
| `accountId` | integer | yes | ID poštanskega računa iz `list_accounts`. |
| `draftFolder` | string | yes | Celotna pot do mape osnutkov, kot jo vrne `list_folders`. |
| `to` | string | yes | Naslovi prejemnikov, ločeni s poglavki. |
| `cc` | string | no | Naslovi prejemnikov v CC, ločeni s poglavki. |
| `subject` | string | no | Privzeto `Re: <original subject>`, ko je podano `originalEmailId`. |
| `body` | string | yes | Vsebina osnutka, največ `Mcp:MaxDraftBytes`. |
| `bodyIsHtml` | boolean | no | `true`, ko je `body` v formatu HTML, privzeto `false`. |
| `originalEmailId` | integer | no | ID arhiviranega e-poštnega sporočila iz `get_email`, na katerega odgovarjate. |

**Result:** `{ success, provider, accountId, draftFolder, messageId, error, candidates }`.
`candidates` navaja zaznate mape osnutkov, ko je predlagana mapa zavrnjena ali ko nobena ni bila najdeni. Uspeh je zabeležen na strani **Logs** kot `DraftCreated`. Omejeno z `Mcp:AllowDraftCreation` (privzeto `false`); dostop do računov ima isto omejitev na uporabnika kot bralne funkcije. Uvoz (IMPORT) računov in prilog ni podprt.

## Rate limiting {#rate-limiting}

MCP strežnik ima lastno politiko omejevanja stopnje prenosov s fiksnim oknom (`"Mcp"`), razdeljeno glede na ne-tajen prefiks API-ključ (prvih 11 znakov tokena `ma_...`), v primeru, ko ni prisoten bearer token, pa se uporabi IP stranke. Budžet je konfiguriran preko `Mcp:RateLimitPerMinute` (privzeto `120` na minuto). Ko je budžet presežen, končališče vrne `429 Too Many Requests` s stolpecem `Retry-After`. To je neodvisno od politike omejevanja stopnje prenosov REST API.

## Beleženje dostopa {#access-logging}

Vsak poziv orodja se beleži skozi isti `IAccessLogService` kot REST API,
z pripadajočim imenom uporabnika in ustreznim tipom dostopa (`Search`, `Open`,
`Download`). Dejavnost MCP je zato vidna na strani **Logs** skupaj z
dejavnostjo REST API in spletnega uporabniškega vmesnika, za enoten revizijski vodil.

## Povezava agenta {#connecting-an-agent}

MCP strežnik uporablja standardni MCP prenosni protokol MCP Streamable HTTP, zato se lahko poveže vsak MCP klijent, ki podpira HTTP. URL je osnovni URL aplikacije plus `/mcp`, npr. `http://localhost:5179/mcp`, ključ API pa je posredovan prek glavičnika `Authorization: Bearer ma_...`.

Za agente, konfigurirane prek standardnega MCP klijentskih JSON datotek, je vnesek videti takole:

```json
{
  "mcpServers": {
    "mail-archiver": {
      "url": "https://archive.example.com/mcp",
      "headers": {
        "Authorization": "Bearer ma_<your-api-key>"
      }
    }
  }
}
```

## Varnostna navodila za izpostavitev na internet {#security-guidance-for-internet-exposure}

MCP strežnik je zasnovan tako, da s privzetimi nastavitvami in spodnjo utrditvijo arhivirana pošta ne more zapustiti sistema brez veljavnega API ključa za posameznika, ki je bil eksplicitno izdajen posameznemu računu. Spodnje točke so **obvezno branje pred izpostavitvijo `/mcp` na internet**.

### Obvezno (preprečevanje izrabljanja / izteka podatkov) {#mandatory-block-exploitation-data-exfiltration}

1. **Le HTTPS.** TLS naj se zaključi na robu (reverse proxy). API ključ (bearer key) preko čistega HTTP lahko nekdo prislušne in ponovno uporabi.
2. **Obdržite `Mcp:Enabled=false`, razen če ga dejansko uporabljate.** Ko je onemogočen, `/mcp` vrne `404` in nobena pot kode ni dosegljiva; to je varna privzeta nastavitev in varno stanje za implementacije, ki ne potrebujejo dostopa AI agentov.
3. **Omejitev hitrosti (rate limiting) je prisiljena na konališču.** Politika `"Mcp"` (`Mcp:RateLimitPerMinute`, privzeto `120`) se uporablja na zemljevidanem konališču `/mcp`. Razdeljena je po nejavnem predponu API ključa (prvih 11 znakov `ma_...` tokena) ali IP naslovu odjemalca, če bearer token ni prisoten. **Zmanjšajte `RateLimitPerMinute`** za izpostavitev na internet (npr. `30`–`60`) — klicanje MCP orodij je zahtevnejše od REST klicov in konališča ne smemo pustiti z visokim proračunom, ko mu lahko dostopajo ne zaupanih odjemalci.
4. **S `X-Forwarded-For` reverse-proxyja je treba previdno zaupati.** Omejevalnik hitrosti se preklopi na `RemoteIpAddress`, kar je pod proxyjem IP naslov proxyja, razen če je v `UseForwardedHeaders` poslodan pravi IP odjemalca. Zagotovite, da vaš proxy pravilno nastavi `X-Forwarded-For` in da ga lahko nastavi le vaš proxy; v nasprotnem primeru lahko napadalec lažno simulira razdelitev omejitve hitrosti.
5. **Ne postavljajte `/mcp` za CDN predvsem (cache).** MCP odgovori so JSON-RPC po posameznem zahtevku in jih nikoli ne smejo biti v predvsem; predvsem bi pokvarilo protokol in razkrile rezultat enega uporabnika drugemu. Označite `/mcp` kot nezaželeno za predvsem na robu (`Cache-Control: no-store`).

### Higiena API ključev (preprečevanje nepooblaščenega dostopa) {#api-key-hygiene-block-unauthorized-access}

6. **Izdajajte namenske, kratkovezne ključe za MCP agente.** En `ma_...` ključ je veljaven tako za `/api` kot za `/mcp`; danes ni razgranitve po protokolih. Zato:
   - Ustvarite **poseben ključ za vsakega agenta** (ne uporabljajte ključa za skripto za poročanje za zunanega LLM agenta).
   - Vedno nastavite kratek `ExpiresAt` in ga rotirajte; ga takoj prekličite, ko je agent upokojen.
   - Obredite ključe, ki jih ima v lasti **omejen (ne upravljačski) uporabnik**, katerega dodeljeni računi so le tisti, ki jih agent potrebuje. Upravljačski ključ omogoča vpogled v *vse* e-poštne račune; omejen ključ omejuje obseg škode.
7. **S ključem API ravnavajte kot s geslo.** Gre za pooblašilno identiteto (bearer credential). Nikoli ga ne vključujte v kodo na strani odjemalca, ga nikoli ne beležite v dnevnike in ga nikoli ne oddajajte v repozitorij. Shranite ga v MCP klijentovo skladišče skrivnosti in ga rotirajte ob sumu na kompromitacijo.
8. **Pregledajte v strani Logs.** Vsak klic orodja je zabeležen v `AccessLogs` (`Search`, `Open`, `Download`) pod uporabnikom, ki ga lasti. Občasno pregledujte MCP dejavnost za nepričakovane vzorce (skokov volumena, branja izven delovnega časa, masovno prenosanje).

### Model zaupanja za vrnjene podatke (preprečevanje škode v nadaljnji fazi) {#trust-model-for-returned-data-block-downstream-harm}

9. **Vsebina e-pošte in priloge so neuniteženi vsebini**, točno tako, kot so prišle v predvsem. Vsebujejo lahko złožko, phishing povezave ali aktivni HTML/JavaScript.
   - `get_email` vrne `htmlBody` **raw in neizčistjeno**. Ne prikazujte tega človeku brez čiščenja (DOMPurify / `HtmlSanitizer` / sandbox). Prikazovanje surovega arhiviranega HTML-ja je vektor za stored-XSS.
   - `get_attachment` vrne surove bajte z originalnim `contentType`. Ne odpirajte in ne izvajajte prilog samodejno; polje `contentType` obravnavajte kot neuniteženo metapodatkovno, ne kot varno navodilo.
   - `get_email_eml` in `get_email_raw` vrneta celotno sporočilo vključno z vsako prilogo. Sledila pravila veljajo za vsak njegov del.
10. **Ne dovolite agentu izvajanja zapisovalnih dejanj na podlagi vsebine e-pošte brez potrditve.** Zloštivo e-poštno sporočilo lahko vsebuje besedilo za prompt-injection, namenjeno porabnemu LLM-ju. V agentovih lastnih logikah zahtevajte dovoljenja in potrditve — sistemski prompt ni varnostna meja.

### Priporočila za obrambo v več slojih {#defense-in-depth-recommendations}

11. **Omejite `/mcp` na omrežni plast**, ko je to izvedljivo (npr. dovolite le IP / VPN obseg gostitelja agenta na reverse proxy-ju), poleg avtentikacije z API ključem. To je najbolj učinkovita nadzorna medida za izpostavitev na internet.
12. **Zmanjšajte `Mcp:AllowAttachmentDownloads` na `false`**, če vaši agenti ne potrebujejo bajt prilog — iztekanje prilog je pot z največjim volumnom podatkov. Metapodatki (ime datoteke, tip vsebine, velikost) se še vedno vrnejo prek `get_email`.
13. **Zmanjšajte `Mcp:MaxAttachmentBytes`** na najmanjšo vrednost, ki jo vaši agenti dejansko potrebujejo (privzeto `10000000` ≈ 10 MB). To določa največji posamezen odgovor, ki ga lahko API ključ izbere s posameznim zahtevkom. Isto velja za `Mcp:MaxMessageBytes`, ali pa nastavite `Mcp:AllowMessageDownloads` na `false`, ko agenti ne potrebujejo celotnih sporočil.
14. **Zmanjšajte `Mcp:MaxResults` in `Mcp:DefaultPageSize`**, da omejite največji rezultat iskanja, ki ga lahko API ključ izbere s posameznim zahtevkom (privzeto `100` / `20`).
15. **Operativno spremljajte `AccessLogs` in zavračanja zaradi omejitve hitrosti** (`429`). Nenaden skok pri enem predponu ključa je signal za preklic tega ključa.

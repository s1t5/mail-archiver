# MCP Server (Model Context Protocol) {#mcp-server-model-context-protocol}

A Mail Archiver egy opcionális **MCP (Model Context Protocol) szervert** szállít, amely a letöltött leveleket a Streamable HTTP transzporthon keresztül teszi elérhetővé az AI ügynökök számára. Ez tükrözi a leolvasásra korlátozott [REST API](API.md)-t: ugyanazok az adatok, ugyanaz a felhasználónkénti jogosultsági modell, ugyanaz az hozzáférési naplózás — csak MCP eszközökként (tools) csomagolva a REST végpontok helyett, így egy LLM ügynök közvetlenül felfedezheti és hívhatja őket.

A cél az, hogy egy AI ügynök a letöltött levelekkel dolgozhasson anélkül, hogy **soha kitérítené a postafiók hitelesítő adatait, vagy kommunikálnia kellene a levél szolgáltatóval.** Egy korlátozott, felhasználónkénti API kulcs egy képesség a *levélarchívum használatára*, nem pedig egy hitelesítő adat a *postafiók reprezentálására* — ez csak a tulajdonos postafiókjahoz tartozó jogosultságokat örökli, ezeket azonnal visszavonhatók az alapvető levelezési fiók megváltoztatása nélkül, és minden hívás bekerül a hozzáférési naplóba.

> ⚠️ **Az MCP szerver alapértelmezés szerint le van kapcsolva.** Ezt explicit módon kell engedélyezni a konfigurációban (lásd: [Enabling the MCP server](#enabling-the-mcp-server)). Ha le van kapcsolva, a `/mcp` végpont `404 Not Found`-et ad vissza.

Az MCP szerver a levélarchívum tekintetében **alapvetően csak olvasható (read-only)**: eszközöket biztosít fiókok listázásához, mappák listázásához, üzenetek kereséséhez, üzenetek olvasásához és csatolmányok letöltéséhez. Soha nem hoz létre, nem módosít és nem töröl archivált adatokat. Az egyetlen kivétel az opcionális írási eszköz `create_draft`, amelyet `Mcp:AllowDraftCreation` szabályoz (alapértelmezés szerint ki van kapcsolva), amely egy friss vázlatot (draft) tárol egy élő postafiók vázlatmappájában, de soha nem küld semmit.

## Mit tehet egy AI ügnesként a Mail Archiver MCP segítségével {#what-an-ai-agent-can-do-with-the-mail-archiver-mcp}

Egy korlátozott API-kulccsal az ügnesz az egész archivumot felfedezhető eszközök készleteként kapja meg, jegyformátumú jelszó, IMAP vagy Graph hozzáférés vagy egyedi integrációs kód nélkül. Tipikus feladatok, vége a körnek:

| Feladat | Ügnesz munkamenet |
| --- | --- |
| Bármi megtalálása | `list_accounts` majd `search_emails` teljes szöveges keresés, dátumtartalom, fiók, mappa vagy irány alapján, majd `get_email` a teljes tartalomért. |
| Válaszok a levelekkel kapcsolatos kérdésekre | Keresés, a találatok elolvasása, majd összefoglalás az archivált szövegből és HTML-tartalomból, a küldő, a címzettek és a dátumok mellécsatolva. |
| Számlák és emlékeztetők nyomon követése | Számlák, emlékeztetők és fizetési értesítések keresése, leérkező dátumok és összegek kinyerése, majd azok átadása egy naptár- vagy feladatrendszerhez. |
| Időpontok nyomon követése | Időpont visszaigazolások keresése, dátum és idő kinyerése, valamint naptári bejegyzések létrehozása emlékeztetőkkel. |
| Mellékletekkel való munka | A `get_email` a mellékletek metaadatait listázza, a `get_attachment` base64 formátumban adja vissza a waytet, például egy PDF számla vagy egy naptári meghívó beolvasásához. |
| Forensika és hit hitelességi ellenőrzések | A `get_email_eml` az archivált mezők alapján építi fel újra az üzenetet, a `get_email_raw` pedig pontosan visszaadja a tárolt eredeti formátumot úgy, ahogy azt kapta meg, így a DKIM, SPF és ARC ellenőrzések valódiak maradnak. |
| Válasz tervezése | `list_folders` a tervezési mappa azonosításához, `get_email` az eredetihez, majd a `create_draft` egy szálhoz kötött válasz tervezetét tárolja a élő postafiókban, hogy az ember áttekinthesse és elküldhesse. Semmi sem küldődik el automatikusan. |
| Az ügnesz tevékenységének auditálása | Minden hívást a tulajdonos felhasználónevekkel az hozzáférési naplóba írnak, amely a Logs oldalon látható a REST és a web-UI tevékenységek mellett. |

Röviden: az archivum marad az egyetlen hiteles forrás, az ügnesz eszközökön keresztül olvassa azt ahelyett, hogy megnyitná a postafiókot, és az egyetlen dolog, amit írhat vissza, egy tervezet, amelyet az embernek még mindig el kell küldenie.

## Tartalomjegyzék {#table-of-contents}

- [Mit tehet egy AI ügynök a Mail Archiver MCP-vel](#what-an-ai-agent-can-do-with-the-mail-archiver-mcp)
- [Az MCP szerver engedélyezése](#enabling-the-mcp-server)
- [Hitelesítés](#authentication)
- [Transport és endpoint](#transport-and-endpoint)
- [Eszközök](#tools)
  - [list_accounts](#list_accounts)
  - [list_folders](#list_folders)
  - [search_emails](#search_emails)
  - [get_email](#get_email)
  - [get_attachment](#get_attachment)
  - [get_email_eml](#get_email_eml)
  - [get_email_raw](#get_email_raw)
  - [create_draft](#create_draft)
- [Sebességkorlátozás](#rate-limiting)
- [Hozzáférési naplózás](#access-logging)
- [Ügynök csatlakoztatása](#connecting-an-agent)
- [Biztonsági útmutató az internetes kitettséghez](#security-guidance-for-internet-exposure)

## Az MCP szerver engedélyezése {#enabling-the-mcp-server}

Az MCP szerver a `appsettings.json` `Mcp` szekciója alatt van konfigurálva (vagy az azonos környezeti változók alatt, pl. `Mcp__Enabled=true`):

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

| Beállítás | Alapértelmezett | Leírás |
| --- | --- | --- |
| `Enabled` | `false` | Fő kapcsoló. Ha `false`, akkor a `/mcp` végpont `404`-at ad vissza. |
| `AllowAttachmentDownloads` | `true` | Ha `false`, akkor a `get_attachment` hibát ad vissza a csatolási байtok helyett. A csatolásokról szóló metaadatokat a `get_email` továbbra is visszatéríti. |
| `DefaultPageSize` | `20` | Az oldalméret, amelyet a `search_emails` használ, ha a hívó elhagyja a `pageSize` paramétert. |
| `MaxResults` | `100` | A `search_emails` oldalméret felső határa; a nagyobb értékeket korlátozzuk. |
| `MaxAttachmentBytes` | `10000000` | A maximális csatolás mérete (байtban), amelyet a `get_attachment` base64 formátumban ad vissza inline módon; a nagyobb csatolásokat elutasítjuk. |
| `AllowMessageDownloads` | `true` | Ha `false`, akkor a `get_email_eml` és a `get_email_raw` hibát ad vissza az üzenet helyett. Egy teljes üzenet tartalmazza a csatolásait, ezért **mind** ez a kapcsoló, **mind** a `AllowAttachmentDownloads` értékének `true` kell lennie; ha bármelyiket kikapcsoljuk, mindkét eszköz lekapcsolódik. |
| `MaxMessageBytes` | `10000000` | A maximális üzenetméret (байtban), amelyet a `get_email_eml` és a `get_email_raw` ad vissza inline módon; a nagyobb üzeneteket elutasítjuk. |
| `AllowDraftCreation` | `false` | Fő kapcsoló a `create_draft` írási eszközhöz. Alapértelmezés szerint ki: a tervezetek a élő postafiókba kerülnek, nem az archivába. |
| `MaxDraftBytes` | `10000000` | A `create_draft` által elfogadott lemez (body) felső határa; a nagyobb lemezeket elutasítjuk. |
| `RateLimitPerMinute` | `120` | Fix ablakos kérési keret API kulcsonként percenként (lásd: [Rate limiting](#rate-limiting)). |

## Hitelesítés {#authentication}

Az MCP szerver ugyanazokkal a **felhasználónkénti API kulcsokkal hitelesít, mint a REST API**, melyeket bearer tokenként küld:

```
Authorization: Bearer ma_<43 url-safe base64 characters>
```

Az API kulcsok a web felületen, az **API Keys** menüpont alatt jönnek létre és kezelhetők. Egy kulcs pontosan ugyanazokat a jogosultságokat örökli, amelyek a tulajdonos felhasználót illetik (a rendszergazda minden fiókot lát; egy korlátozott jogosultságú felhasználó csak a hozzá rendelt fiókokat lát). A kulcsok függetlenül a zugló alatti e-mail fióktól visszavonhatók vagy lejárhatók. Lásd a [REST API hitelesítés szakasz](API.md#authentication) részleteket a teljes kulcs-életciklusról és jogosultság-modellről — az MCP kulcsok nem stanulnak külön hitelesítő tárolóként.

Amikor az MCP szerver le van engedélyezve, vagy nincs/érvénytelen bearer token érkezik, az endpoint sorban `404` / `401` választást ad vissza (soha nem irányít át a bejelentkezési oldalra).

## Transport és végpont {#transport-and-endpoint}

Az MCP szerver a **Streamable HTTP** transportot használ, és a következő helyen van csatolva:

```
POST /mcp
```

**Stateless** (állapot nélküli) módban fut (egy JSON-RPC kérés minden HTTP kéréshez), ami a javasolt mód olyan szerverek számára, amelyek nem igényelnek szerverről a kliens felé irányuló kéréseket, például sampling vagy elicitation esetén. A eszközök a standard MCP `tools/list` kérés útján fedezhetők fel, és a `tools/call` segítségével hívhatók meg.

## Eszközök {#tools}

### list_accounts {#list_accounts}

Listázza azokat a e-mail fiókokat, amelyekhez a jelenlegi API kulcs hozzáféréssel rendelkezik. Visszaadja a következőket: `id`, `name`, `emailAddress`, `provider`, `isEnabled` és `lastSync`.

**Paraméterek:** nincs.

**Eredmény:** fiókobjektusok tömbje. Használja a visszaadott `id` értéket a `list_folders` és `search_emails` használatához.

### list_folders {#list_folders}

Egyetlen e-mail-fiók mappatrécét listázza, mappánkénti e-mail számlálókkal együtt.

**Paraméterek:**

| Név | Típus | Szükséges | Leírás |
| --- | --- | --- | --- |
| `accountId` | integer | igen | Az e-mail-fiók azonosító (a `list_accounts` alapján). |

**Eredmény:** mappatípusú objektumok tömbje, amelyek mindegyike tartalmaz `name`, `fullPath`, `totalCount`,
`level` és rekurzív `children` értékeket. Üres listát ad vissza, ha a fiók nem létezik,
vagy a kulcs nincs meghalvájazva hozzájuk.

### search_emails {#search_emails}

Archív e-maileket keres a teljes szöveges lekérdezés, dátumtartomány, fiók, mappa és irány alapján.

**Paraméterek:**

| Név | Típus | Kötelező | Leírás |
| --- | --- | --- | --- |
| `q` | string | nem | Teljes szöveges keresési lekérdezés (tárgy, tartalom, feladó/címzett). |
| `from` | string (ISO-8601) | nem | UTC dátum/idő szűrő (küldött dátuma: `from` vagy utóbb). |
| `to` | string (ISO-8601) | nem | UTC dátum/idő szűrő (küldött dátuma: `to` vagy korábban). |
| `accountId` | integer | nem | Korlátozás egyetlen e-mail fiók azonosítóra. |
| `folder` | string | nem | Korlátozás egyetlen mappa teljes elérési útjára (pl. `INBOX`). |
| `direction` | string | nem | `incoming` vagy `outgoing`. |
| `page` | integer | nem | 1-al kezdődő oldalszám (alapértelmezett `1`). |
| `pageSize` | integer | nem | Oldalméret; korlátozva `[1, MaxResults]` értékre. `0` használja a `DefaultPageSize` értéket. |
| `sortBy` | string | nem | `sentdate` (alapértelmezett), `receiveddate`, `subject`, `from`, `to`. |
| `sortOrder` | string | nem | `asc` vagy `desc` (alapértelmezett `desc`). |

**Eredmény:** egy oldaltáblázatos objektum `items` (e-mail összefoglalók tömbje), `page`, `pageSize`, `totalItems`, `totalPages` elemekkel. Minden összefoglaló tartalmaz `id`, `accountId`, `subject`, `from`, `to`, `sentDate`, `isOutgoing`, `hasAttachments` és `folderName` adatokat. A teljes tartalomhoz és csatolmányok listájához adja át a visszaadott `id` értéket a `get_email` függvénynek.

### get_email {#get_email}

Egyetlen archivált e-mail teljes tartalmát szerezve be.

**Paraméterek:**

| Name | Type | Required | Description |
| --- | --- | --- | --- |
| `id` | integer | yes | Az archivált e-mail azonosító (a `search_emails` alapján). |

**Eredmény:** egyetlen e-mail objektum minden összefoglaló mezőjével, valamint `cc`, `bcc`,
`receivedDate`, `messageId`, `textBody`, `htmlBody` és `attachments` (egy `{ id, fileName, contentType, size }` tömb) és `hasRawMessage` (arról, hogy
`get_email_raw` vissza tudja-e adni az eredetit) elemekkel. `null`-t ad vissza, ha az e-mail nem
létezik, vagy a kulcs nincs jogosult a hozzá tartozó fiókhoz.

### get_attachment {#get_attachment}

Letölt egyetlen e-mail mellékletet base64 blob formátumban.

**Paraméterek:**

| Name | Type | Required | Description |
| --- | --- | --- | --- |
| `id` | integer | yes | Az archivált e-mail azonosító, amelyhez a melléklet tartozik. |
| `attachmentId` | integer | yes | A melléklet azonosítója (a `get_email` `attachments` alapján). |

**Eredmény:** egy objektum `id`, `emailId`, `fileName`, `contentType`, `size`
és `base64Data` elemekkel (a nyers mellékletбайtok, base64 kódolva). A függvény hibát
jelent vissza, ha `Mcp:AllowAttachmentDownloads=false`, ha a melléklet túllépi a
`Mcp:MaxAttachmentBytes` méretet, vagy ha a kulcs nincs jogosult az e-mail
fiókjához.

### get_email_eml {#get_email_eml}

Egy e-mailt ad vissza teljes RFC 5322 üzenetként (`.eml`), amelyet a mentett mezőkből építت fel: a tárolt fejlécek (`Received`, `Authentication-Results`, `X-Spam-*`, …), a törzsszövegek és csatolmányok. Minden archivált e-mailnél működik, de az eredmény nem byte-szintesen azonos az eredetivel, így a DKIM aláírások nem ellenőrizhetők vele — ehhez használja a [`get_email_raw`](#get_email_raw) funkciót. Tükrözi az `GET /api/v1/emails/{id}/eml` értéket.

**Paraméterek:**

| Név | Típus | Kötelező | Leírás |
| --- | --- | --- | --- |
| `id` | integer | yes | Az archivált e-mail azonosító (a `search_emails` alapján). |

**Eredmény:** egy objektum `emailId`, `kind` (`eml`), `source` (`null`), `sha256`, `size`, `encoding` és `content` értékekkel. Az `content` az üzenet szövege, ha az `encoding` értéke `utf-8`, és az üzenet base64-kódolva, ha az `encoding` értéke `base64` (az olyan üzeneteknél, amelyek nem érvényes UTF-8, így egyik byte sem változik meg). Az eszköz hibát ad vissza, ha `Mcp:AllowMessageDownloads=false`, ha az üzenet meghaladja a `Mcp:MaxMessageBytes` méretet, vagy ha a kulcs nincs jogosult az e-mail fiókjához.

### get_email_raw {#get_email_raw}

Visszaadja az eredeti üzenetet pontosan úgy, ahogy megérkezett, spamszűrés, DKIM/SPF/ARC ellenőrzés vagy informatikai vizsgálatok céljából. Csak akkor elérhető, ha az eredetit az archiváláskor elmentették (`RawMessages:Enabled`, lásd a [Original Message Storage Settings](Setup.md#-original-message-storage-settings) beállításokat); `get_email` azt jelzi, mint `hasRawMessage`. Tükrözi az `GET /api/v1/emails/{id}/raw` értéket.

**Paraméterek:**

| Name | Type | Required | Description |
| --- | --- | --- | --- |
| `id` | integer | yes | Az archivált e-mail azonosító (a `search_emails` alapján). |

**Eredmény:** ugyanaz az objektum, mint az `get_email_eml`, de `kind` `raw`, ahol az `source` azt mutatja, hogyan rögzítette az eredeti üzenetet (`imap`, `graph`, `eml-file` — pontos másolatok — vagy `serialized`, amelyet a parser átírott, a sorvégek CRLF formátumra normalizálva), és `sha256` az archiváláskor rögzített ellenőrző összeg (checksum). Ugyanazokat a hibákat adja vissza, mint az `get_email_eml`, és hibát jelez, ha az e-mailhez nem tárolt eredeti példány található.

A byte-okat onnan olvassák ki, ahol tárolták őket — az adatbázisból vagy egy fájlból, az archiváláskor alkalmazott `RawMessages:Storage` függvényében (lásd a [Storage backend](RawMessages.md#storage-backend) részt). Az `RawMessages:FileSystem:VerifyChecksumOnRead` (alapértelmezett `true`) esetén a fájlt újra összegzi (re-hash), mielőtt visszaadná; ha egy üzenet tartalma már nem egyezik a rögzített ellenőrző összeggel, azt hibával utasítja el, nem pedig visszaadja.

### create_draft {#create_draft}

Egy tervezett üzenetet hoz létre egy élő postafiók tervezetek mappájában. Ez az egyetlen írási eszköz. Soha nem küld levelet: a tervezett levél a postafiókban várakozik, amíg egy ember áttekinti, szerkeszti és elküldi.

Munkafolyamat egy archivált levélre válaszoló ügynök számára:

1. Hívja a `list_accounts`-t a fiók megtalálásához.
2. Hívja a `list_folders`-t a megadott fiókhoz, és válassza ki a tervezetekként jelölt mappát (ismerős tervezeti mappa, IMAP special-use `\Drafts`, vagy olyan név, mint a `Drafts` / `Entwürfe`). Soha ne válasszon `INBOX` vagy küldött levelek mappát.
3. Hívja a `get_email`-ot az eredeti levélhez.
4. Készítse össze a választ, és hívja a `create_draft`-et a kiválasztott tervezeti mappával.

A szerver újra ellenőrzi a javasolt mappát a live mappa lista alapján, és elutasítja a nem tervezeti mappákat a jelöltek listájával. `originalEmailId` esetén a tárgy alapértelmezetten `Re: <original subject>`, a `In-Reply-To` / `References` pedig az eredetire mutat. A tervezetet az IMAP tervezet jelzéssel (`AppendAsync` `MessageFlags.Draft`-mal) adja hozzá, és `IsDraft=true` segítségével hozza létre a Microsoft Graph-on. A tervezeti mappa soha nem kerül automatikusan létrehozásra; ha nincs ilyen mappa, a hívás hibával tér vissza a jelöltek listájával. Ezzel létrehozott tervezetek a következő szinkronizáláskor vissza szinkronizálódhatnak az архівbe, hacsak a mappát nem zárják ki.

**Paraméterek:**

| Név | Típus | Kötelező | Leírás |
| --- | --- | --- | --- |
| `accountId` | integer | igen | Mail account id a `list_accounts`-ból. |
| `draftFolder` | string | igen | A tervezeti mappa teljes útvonala, ahogy a `list_folders` visszaadja. |
| `to` | string | igen | Címzettek címei, vesszővel elválasztva. |
| `cc` | string | nem | CC címzettek címei, vesszővel elválasztva. |
| `subject` | string | nem | `Re: <original subject>` alapértelmelettel, ha `originalEmailId` megadva van. |
| `body` | string | igen | Tervezett levél tartalma, legfeljebb `Mcp:MaxDraftBytes`. |
| `bodyIsHtml` | boolean | nem | `true`, ha `body` HTML, alapértelmezetten `false`. |
| `originalEmailId` | integer | nem | Archivált e-mail azonosító a `get_email`-ből, amire válaszolni kell. |

**Eredmény:** `{ success, provider, accountId, draftFolder, messageId, error, candidates }`.
A `candidates` felsorolja a felismert tervezeti mappákat, ha a javasolt mappa elutasításra került, vagy nem található volt ilyen mappa. A sikeres művelet a **Logs** oldalon `DraftCreated`-ként kerül feljegyzésre. `Mcp:AllowDraftCreation` szabályozza (alapértelmezetten `false`); a fiók elérése ugyanazt a felhasználónkénti korlátozást alkalmazza, mint a read eszközök. Az IMPORT fiókok és csatolmányok nem támogatottak.

## Sebességkorlátozás {#rate-limiting}

A MCP szerver saját, fix ablakos (fixed-window) sebességkorlátozási szabályzatral rendelkezik (`"Mcp"`), amely a nem titkos API-kulcs előtag (a `ma_...` token első 11 karaktere) alapján van particionálva, és visszamenőleg a kliens IP-címét használja, amennyiben nincs jelen bearer token. A keret `Mcp:RateLimitPerMinute` keresztül van konfigurálva (alapértelmezés szerint `120` percenként). Túllépés esetén az endpoint `429 Too Many Requests` értéket ad vissza `Retry-After` fejléc mellett. Ez független a REST API sebességkorlátozási szabályzatától.

## Access logging {#access-logging}

Minden eszközhívás ugyanazon `IAccessLogService` keresztül kerül naplózásra, mint a REST API,
a tulajdonos felhasználónévvel és a megfelelő hozzáférési típussal (`Search`, `Open`,
`Download`). Az MCP aktivitás tehát látható a **Logs** oldalon a
REST API és a web-UI aktivitások mellett, egyetlen audit nyomvonal érdekében.

## Az ügynök csatlakoztatása {#connecting-an-agent}

Az MCP szerver a szabványos MCP Streamable HTTP transport protokollt használja, így bármely HTTP-t támogató MCP kliens csatlakozhat hozzá. A URL az alkalmazás alap URL-je, kiegészítve `/mcp`-gyel, pl. `http://localhost:5179/mcp`, az API kulcsot pedig a `Authorization: Bearer ma_...` header segítségével kell megadni.

A szabványos MCP kliens JSON-en keresztül konfigurált ügynökökhöz egy bejegyzés így néz ki:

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

## Biztonsági útmutató az internetes kitettséghez {#security-guidance-for-internet-exposure}

Az MCP szervert úgy tervezték, hogy a gyári beállításokkal és az alábbi szigorítási lépésekkel alkalmazva, a rögzített levelek nem távozhassanak a rendszerből egy érvényes, felhasználónkénti API-kulcs nélkül, amelyet kifejezetten egy fiókhoz társítottak. Az alábbi pontok **kötelező olvasmányai `/mcp` internetes kitételét megelőzően**.

### Kötelező (kiszolgáltatottság és adatlopás megakadályozása) {#mandatory-block-exploitation-data-exfiltration}

1. **Csak HTTPS.** A TLS-végpontot a peremhatáron (reverse proxy) kezelje. A plain HTTP felett továbbított bearer API-kulcs lehallgatılabilir és újrafelhasználható.
2. **Tartsa fenn `Mcp:Enabled=false`-t, hacsak nem ténylegesen használja.** Ha letiltva van, `/mcp` `404`-at ad vissza, és egyik kódút sem érhető el; ez a biztonságos alapértelmezett és a biztonságos állapot azoknak a telepítéseknél, amelyek nem igényelnek AI-agent hozzáférést.
3. **Sebбességkorlátozás (rate limiting) alkalmazása a végponton.** A `"Mcp"` szabályzat (`Mcp:RateLimitPerMinute`, alapértelmezett `120`) a térképezett `/mcp` végpontra kerül alkalmazásra. Ez a nem titkos API-kulcs előtag (az `ma_...` token első 11 karaktere) vagy a kliens IP alapján különül el, ha nincs jelen bearer token. **Csökkentse a `RateLimitPerMinute` értékét** az internetes kitettség esetén (pl. `30`–`60`) — az MCP eszközhívások (tool calls) nehezebbek, mint a REST hívások, és a végpontnak nem szabad magas keretnél maradnia, ha nem megbízható kliensek érhetik el.
4. **A reverse-proxy `X-Forwarded-For`-t óvatosan kell bízni.** A sebességkorlátozó a `RemoteIpAddress`-ra vált át, amely proxy alatt a proxy IP-je, hacsak nem táplálják a `UseForwardedHeaders`-be a valódi kliens IP-t. Győződjön meg róla, hogy a proxije helyesen állítja a `X-Forwarded-For`-öt, és hogy csak az Ön proxije állíthatja azt; különben egy támadó hamisíthatja a sebességkorlátozás szerinti bontást.
5. **Ne helyezzen `/mcp`-ot CDN cache mögé.** Az MCP válaszok per-request JSON-RPC típusúak, és soha nem szabad őket cache-elni — a cache-elés megszakítaná a protokoll működését, és egy felhasználó eredményét kiszivárogathatná egy másikhoz. Jelölje a `/mcp`-et cache-elhetetlennek a peremhatáron (`Cache-Control: no-store`).

### API-kulcs higiénia (szavtalatlan hozzáférés megakadályozása) {#api-key-hygiene-block-unauthorized-access}

6. **Kifejezetten MCP agentekhez tartozó, rövid élettartamú kulcsokat állítson ki.** Egyetlen `ma_...` kulcs érvényes mind a `/api`, mind a `/mcp` számára; ma még nincs protokollonkénti kör (scope). Ezért:
   - Hozzon létre **külön kulcsot minden agenthez** (ne használjon újra egy jelentési szkripthez tartozó kulcsot külső LLM agenthez).
   - Mindig állítson be rövid `ExpiresAt`-t, és csörtezzét (rotate); vonja vissza azonnal, ha az agent leáll/megszüntet.
   - Preferálja a **korlátozott (nem admin) felhasználóhoz** tartozó kulcsokat, akinek az egyetlen hozzárendelt fiókja az, amire az agentnek szüksége van. Egy admin kulcs minden levelezési fiókhoz hozzáférést biztosít; egy korlátozott kulcs csökkenti a károk körét (blast radius).
7. **Kezelje az API-kulcsot úgy, mint egy jelszót.** Ez egy bearer hitelesítő adat. Soha ne ágyazza be a kliens oldali kódba, soha ne logolja, és soha ne committeleyin egy repo-ba. Tegye a kulcsot az MCP kliens titkos tárolójába (secret store), és csörtezzét gyanús kompromisszum esetén.
8. **Audit a Logs oldalon.** Minden eszközhívás rögzítve van a `AccessLogs`-ban (`Search`, `Open`, `Download`) a tulajdonos felhasználó alatt. Időszorosan ellenőrizze az MCP aktivitást a váratlan mintázatok tekintetében (mennyiségi ugrások, munkaidő outside-nya, tömegletöltések).

### Visszaküldött adatok bizalmi modellje (utánfolytató kár megakadályozása) {#trust-model-for-returned-data-block-downstream-harm}

9. **Az e-mail testek és csatolmányok megbízhatatlan tartalmak**, pontosan ugyanazok, amilyenek voltak, amikor megérkeztek a postafiókba. Tartalmazhatnak kártékony szoftvert, phishing linkeket vagy aktív HTML/JavaScript-et.
   - A `get_email` `htmlBody` formátumot **nyers és tisztázatlan (unsanitized)** módon adja vissza. **Ne** jelenítse meg ember számára tisztítás nélkül (DOMPurify / `HtmlSanitizer` / sandbox). A nyers archivált HTML megjelenítése tárolt XSS (stored-XSS) vektor.
   - A `get_attachment` a nyers byte-okat adja vissza az eredeti `contentType`-lel. **Ne** nyissa meg vagy futtassa ki automatikusan a csatolmányokat; kezelje a `contentType` mezőt megbízhatatlan metadatként, ne pedig biztonságos utasításként.
   - A `get_email_eml` és a `get_email_raw` a teljes üzenetet adja vissza minden csatolmányával együtt. Ugyanezek a szabályok érvényesek minden részre.
10. **Ne hagyja, hogy az agent írási műveleteket végezzen az e-mail tartalma alapján megerősítés nélkül.** Egy rosszindulatú e-mail prompt-injection szöveget tartalmazhat, amely a fogyasztó LLM felé irányul. Kényszerítse a jogosultságok és a megerősítések ellenőrzését az agent saját logikájában — a rendszer prompt (system prompt) nem számít biztonsági határvonalnak.

### Mélységben védekező (Defense-in-depth) ajánlások {#defense-in-depth-recommendations}

11. **Korlátozza a `/mcp`-öt a hálózati rétegen**, ahol lehetséges (pl. csak az agent host IP-jának / VPN tartományának engedélyezése a reverse proxynél), az API-kulcs hitelesítés mellett. Ez a leghatékonyabb egyetlen kontroll az internetes kitettség ellen.
12. **Csökkentse a `Mcp:AllowAttachmentDownloads`-ot `false`-re**, ha az agenteknek nincs szükségük a csatolmány byte-okra — a csatolmányok kiszivárogtatása a legnagyobb adatmennyiségű útvonal. A metaadatok (fájlnév, típus, méret) továbbra is visszaküldődnek a `get_email` prostředén keresztül.
13. **Csökkentse a `Mcp:MaxAttachmentBytes`-et** a legkisebb értékre, amire az agentek ténylegesen szükségük van (alapértelmezett `10000000` ≈ 10 MB). Ez korlátozza a legnagyobb egyes válasz méretét, amit egy API-kulcs kérésenként lekérhet. Ugyanez vonatkozik a `Mcp:MaxMessageBytes`-re is, vagy állítsa a `Mcp:AllowMessageDownloads`-t `false`-ra, ha az agenteknek nincs szükségük a teljes üzenetekre.
14. **Csökkentse a `Mcp:MaxResults`-et és a `Mcp:DefaultPageSize`-öt**, hogy korlátozza a legnagyobb keresési eredményt, amit egy API-kulcs kérésenként lekérhet (alapértelmezett `100` / `20`).
15. **Operatív módon figyelje a `AccessLogs`-at és a sebességkorlátozási elutasításokat** (`429`). Egyetlen kulcs előtag hirtelen ugrása jelez, hogy vonja vissza azt a kulcsot.

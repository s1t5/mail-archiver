# 🔄 Sincronização de E-mail (Sincronização Rápida vs. Completa) {#mail-synchronization-quick-vs-full-sync}

[← Voltar para o Índice da Documentação](index.md)

## 📋 Visão Geral {#overview}

O Mail Archiver sincroniza automaticamente cada Caixa de correio habilitada em segundo plano através do `MailSyncBackgroundService`. O serviço executa um loop de polling curto (a cada 60 s), determina quais Contas estão pendentes e as sincroniza — até `MailSync:MaxConcurrentSyncs` Contas em paralelo dentro de um ciclo — antes de reagendar cada Conta de acordo com seu próprio intervalo de sincronização. Os intervalos podem ser configurados globalmente via `appsettings.json` e substituídos por Conta a partir da página de Criar/Editar.

Existem dois modos de sincronização distintos:

| Modo | Acionado por | Escopo |
|------|--------------|-------|
| **Sincronização Rápida** (incremental) | A cada ciclo de sincronização (intervalo por Conta) | Apenas mensagens novas/alteradas desde a última Sincronização bem-sucedida |
| **Sincronização Completa** (resync) | Nova Conta, botão manual, `AlwaysForceFullSync`, ou intervalo de Sincronização Completa por Conta / global | Todas as mensagens em cada Pasta não excluída |

Ambos os modos são seguros para execução repetida – o Mail Archiver detecta duplicatas e ignora mensagens que já estão arquivadas. Um e-mail é contado como uma duplicata quando o `MessageId` já está no Arquivo e o assunto e a data de envio coincidem dentro de um dia; se qualquer uma das datas for desconhecida, apenas o assunto é comparado. A sincronização M365 e a importação EML/MBOX tratam adicionalmente uma mensagem como uma duplicata quando o remetente, destinatários, assunto e hora de envio coincidem dentro de dois segundos, mas apenas quando a mensagem de entrada ou a cópia arquivada não possui um `MessageId` utilizável. Dois `MessageId` reais, mas diferentes, são sempre dois e-mails diferentes; a impressão digital não os pareia mais.

A janela de um dia é deliberada, porque linhas mais antigas podem ser armazenadas com um deslocamento de fuso horário. A compensação é que um remetente que reutiliza um `MessageId` para um assunto inalterado **com mais frequência do que uma vez por dia** (por exemplo, um lembrete a cada poucas horas) ainda pode ser confundido com uma duplicata: o e-mail posterior é então ignorado no arquivamento e, com a opção de excluir após o arquivamento habilitada, excluído do servidor sem nunca ser arquivado. E-mails enviados com um dia inteiro ou mais de diferença são sempre arquivados separadamente.

---

## 🔁 O Ciclo de Sincronização em um Relance {#the-sync-cycle-at-a-glance}

```mermaid
%%{init: {"flowchart": {"rankSpacing": 22, "nodeSpacing": 30, "padding": 6}}}%%
flowchart TD
    A[Background tick picks the most<br/>overdue accounts, up to MaxConcurrentSyncs] --> B{LastSync is<br/>the Unix epoch?}
    B -->|Yes| C[Full Sync<br/>every message]
    B -->|No| D[Quick Sync<br/>LastSync minus 12 h]
    C --> E[Walk the folders]
    D --> E
    E -->|missing| F[Missing folder<br/>does not hold LastSync back]
    E -->|fails| G[Failed folder<br/>holds LastSync back]
    E -->|readable| H[Archive new messages,<br/>skip duplicates,<br/>advance the checkpoint]
    F --> I{Any failed message<br/>or failed folder?}
    G --> I
    H --> I
    I -->|Yes| J[LastSync stays put<br/>next cycle re-reads the window]
    I -->|No| K[LastSync = now<br/>checkpoints dropped]
    J --> L[Retention passes]
    K --> L
```

A última decisão é a que importa. `LastSync` avança apenas quando a execução
termina sem mensagens com falha **e** sem pastas com falha. É por isso que uma
Caixa de correio com uma única pasta ilegível continua relendo a mesma janela em vez
de passar silenciosamente por ela — e por que uma execução que termina prematuramente (timeout, cancelamento, limite de taxa) custa uma releitura em vez de perder e-mails.

---

## ⚡ Sincronização Rápida (Sincronização Incremental) {#quick-sync-incremental-sync}

A sincronização rápida é o modo de operação normal que é executado automaticamente no intervalo configurado. O padrão global é `MailSync:IntervalMinutes` minutos (padrão 15); cada Conta pode substituir isso com seu próprio valor `SyncIntervalMinutes` definido na página Criar/Editar (deixe vazio para usar o padrão global).

### Como funciona {#how-it-works}

1. Para cada Conta habilitada (excluindo contas de provedor `IMPORT`), o serviço lê o timestamp `LastSync` da Conta.
2. Um filtro de data é construído a partir de `LastSync`:
   - **IMAP**: `SearchQuery.DeliveredAfter(LastSync − 12 hours)`
   - **M365 (Graph)**: `receivedDateTime ge (LastSync − 12 hours)`
3. A sobreposição de 12 horas é intencional. Ela captura mensagens que foram entregues pelo provedor após o início da sincronização anterior, mas com um timestamp de servidor ligeiramente mais antigo, e tolera pequenas variações de relógio entre o servidor de e-mail e o host do Mail Archiver. Duplicatas são filtradas pela verificação de duplicatas, portanto, a sobreposição nunca cria entradas duplas.
4. Para cada Pasta não excluída, a lista de mensagens filtradas é buscada em lotes e arquivada. Mensagens existentes são ignoradas.
5. Em caso de **conclusão bem-sucedida** (sem mensagens que falharam, sem pastas que falharam como um todo, sem atingir o limite de taxa), `LastSync` é definido como `DateTime.UtcNow` e o próximo ciclo começa a partir desse ponto.
6. Se **qualquer mensagem falhar** no processamento, ou se **qualquer Pasta não puder ser sincronizada de forma alguma** (veja [Pastas Que Falham Como um Todo](#-folders-that-fail-as-a-whole)), `LastSync` **não** é atualizado, portanto o próximo ciclo tenta novamente a mesma janela.
7. Se a Conta sofrer **limite de taxa** (veja [Tratamento de Limite de Taxa](RateLimitHandling.md)), `LastSync` também é deixado intacto e a Sincronização é retomada a partir de um checkpoint por Pasta assim que a cota diária for redefinida.

### Quando você a vê {#when-you-see-it}

- Automaticamente, a cada poucos minutos, para todas as Contas habilitadas.
- Após a conclusão da sincronização inicial de uma nova Conta (o primeiro ciclo é uma Sincronização Completa, veja abaixo).
- Nenhuma ação do usuário é necessária.

## 🗄️ Sincronização Completa (Resync) {#full-sync-resync}

Uma Sincronização Completa ignora o filtro de data e baixa **cada** mensagem em cada pasta não excluída do servidor, independentemente da idade.

### O que aciona uma Sincronização Completa {#what-triggers-a-full-sync}

Uma Sincronização Completa é acionada sempre que o `LastSync` de uma Conta é definido para o epoch Unix (`1970-01-01T00:00:00Z`). Isso acontece em quatro situações:

1. **Nova Conta** – Cada Conta IMAP ou M365 recém-criada começa com `LastSync = 1970-01-01`. O primeiro ciclo de sincronização agendado para essa Conta é, portanto, automaticamente uma Sincronização Completa, que realiza a importação inicial do Arquivo.
2. **Botão manual "Full Resync"** – Na página *Account Details*, o botão **Full Resync** (`MailAccounts/Resync`) redefine `LastSync` para o epoch e inicia a sincronização imediatamente em primeiro plano na requisição.
3. **`MailSync:AlwaysForceFullSync = true`** – Quando esta flag de configuração está habilitada, o serviço de segundo plano redefine `LastSync` para o epoch para **cada Conta habilitada no início de cada ciclo de sincronização**. Isso efetivamente transforma cada ciclo em uma Sincronização Completa. Isso é destinado apenas para solução de problemas e deve ser desativado assim que o problema for resolvido, pois aumenta drasticamente a carga no servidor de e-mail e na instância do Mail Archiver.
4. **Intervalo de Sincronização Completa global ou por Conta** – Quando uma Conta tem `FullSyncIntervalHours` definido (página Create/Edit), ou o padrão global `MailSync:FullSyncIntervalHours` é configurado em `appsettings.json`, o serviço de segundo plano aciona automaticamente uma Sincronização Completa assim que esse intervalo decorre desde a última sincronização completa da Conta (`LastFullSync`). O valor por Conta tem precedência; quando nenhum dos dois está definido, nenhuma sincronização completa automática é executada e apenas o botão de resincronização manual (e `AlwaysForceFullSync` acima) permanecem. Após a conclusão da sincronização completa, `LastFullSync` é atualizado para `DateTime.UtcNow` para que a próxima sincronização completa seja agendada a partir desse ponto.

### Comportamento durante uma Sincronização Completa {#behavior-during-a-full-sync}

- Nenhum filtro `DeliveredAfter` / `receivedDateTime ge …` é aplicado. O servidor é solicitado a retornar todas as mensagens na pasta.
- Se o servidor retornar menos resultados do que a pasta realmente contém (alguns servidores IMAP limitam os resultados de `SEARCH`), o Mail Archiver detecta a discrepância e recorre à busca de todos os `UniqueId`s por número de sequência, para que nenhuma mensagem seja descartada silenciosamente.
- Mensagens que já estão no Arquivo são detectadas como duplicadas e ignoradas – a cópia arquivada existente **não** é sobrescrita. Se um duplicado for encontrado em um nome de pasta diferente do anterior, o campo `FolderName` armazenado é atualizado para refletir a localização atual.
- Para Caixas de correio muito grandes, a Sincronização Completa pode levar várias horas ou até dias. Quando o rastreamento de largura de banda está habilitado, a sincronização pausa graciosamente na cota diária e retoma a partir de checkpoints por pasta no dia seguinte (veja [Rate Limit Handling](RateLimitHandling.md)).
- `LastSync` é atualizado para `DateTime.UtcNow` apenas após uma Sincronização Completa ser concluída sem mensagens falhas e sem pastas falhas, exatamente como uma Sincronização Rápida.

### Quando usar uma Sincronização Completa manual {#when-to-use-a-manual-full-sync}

Use o botão **Full Resync** quando:

- Você alterou a lista de **pastas excluídas** da Conta e deseja confirmar se o Arquivo corresponde à seleção atual.
- Você suspeita que o Arquivo está sem mensagens (ex: após uma migração de servidor, uma interrupção do provedor ou um incidente de desvio de relógio).
- Você migrou a Caixa de correio para um backend diferente e deseja verificar a integridade.
- Você deseja detectar novamente mensagens que foram movidas entre pastas no servidor.
- Pastas que antes eram invisíveis para o Mail Archiver tornaram-se visíveis novamente — ex: pastas do Outlook.com criadas através de clientes de terceiros que foram filtradas da listagem de pastas IMAP até serem renomeadas via interface web (veja [Personal Microsoft Account Setup → Troubleshooting](MSA_Outlook_Setup.md#-troubleshooting)). Uma Sincronização Completa é necessária porque uma Sincronização Rápida não preencheria as mensagens mais antigas nessas pastas.

**Não** use a Sincronização Completa:

- Como uma operação regular – ela coloca uma carga desnecessária no provedor e na sua instância do Mail Archiver.
- Para "atualizar" corpos de mensagens ou metadados – duplicatas são ignoradas, portanto, as cópias arquivadas existentes não são atualizadas por uma Sincronização Completa. Para substituir uma mensagem arquivada, você deve excluí-la do Arquivo primeiro e, em seguida, executar uma sincronização (Rápida ou Completa).
- Permanentemente via `AlwaysForceFullSync=true` – mantenha isso desativado em produção. É uma chave de diagnóstico, não um modo de operação.

## 🆚 Sincronização Rápida vs. Sincronização Completa em um Relance {#quick-sync-vs-full-sync-at-a-glance}

| Aspecto | Sincronização Rápida | Sincronização Completa |
|--------|-----------|-----------|
| Filtro de data | `LastSync − 12 h` até agora | Nenhum (todas as mensagens) |
| Volume típico | Algumas novas mensagens | Caixa de correio inteira |
| Duração | Segundos a minutos | Minutos a dias (dependendo do tamanho da Caixa de correio e dos limites do provedor) |
| Impacto na largura de banda | Baixo | Alto |
| `LastSync` atualizado em caso de sucesso | Sim | Sim |
| `LastSync` atualizado em caso de falha / limite de taxa | Não (tentar no próximo ciclo) | Não (retomar do ponto de verificação) |
| Tratamento de duplicatas | Ignorar mensagens já arquivadas | Ignorar mensagens já arquivadas |
| Acionado por | Agendador (intervalo por Conta) | Nova Conta, botão manual, `AlwaysForceFullSync` ou intervalo de Sincronização Completa |
| Recomendado para | Operação diária | Importação inicial e verificação ocasional |

## ⚙️ Configuração {#configuration}

O comportamento de sincronização é controlado pela seção `MailSync` de `appsettings.json` (ou variáveis de ambiente `MailSync__*` no Docker). Consulte [Setup.md](Setup.md) para a lista completa de parâmetros.

| Configuração | Padrão | Descrição |
|---------|---------|-------------|
| `MailSync:IntervalMinutes` | `15` | Padrão global para o intervalo de sincronização por Conta, em minutos. Cada Conta pode sobrescrever isso na página de Criar/Editar (deixe vazio para usar este padrão). |
| `MailSync:FullSyncIntervalHours` | _não definido_ | Padrão global opcional para resincronizações completas automáticas, em horas. Quando não definido (o padrão), nenhuma sincronização completa automática é executada, a menos que um valor de `FullSyncIntervalHours` por Conta seja definido. Valores por Conta sobrescrevem isso. |
| `MailSync:TimeoutMinutes` | `0` (nenhum) | Tempo limite de sincronização por Conta. Uma sincronização que dure mais tempo para na próxima fronteira de mensagem e retoma na próxima execução. `0` (o padrão, ou qualquer valor não positivo) significa que não há tempo limite. Consulte [Interrompendo uma Sincronização Antecipadamente](#-stopping-a-sync-early). |
| `MailSync:ConnectionTimeoutSeconds` | `300` | Tempo limite de conexão IMAP. |
| `MailSync:CommandTimeoutSeconds` | `600` | Tempo limite de comando IMAP. |
| `MailSync:AlwaysForceFullSync` | `false` | Quando `true`, cada ciclo é uma Sincronização Completa para todas as Contas. **Apenas para diagnósticos – mantenha desativado em produção.** |
| `MailSync:IgnoreSelfSignedCert` | `false` | Aceitar certificados TLS autoassinados (raiz não confiável, cadeia incompleta) e incompatibilidades de hostname para conexões IMAP — por exemplo, Proton Bridge, cujo certificado é emitido para `127.0.0.1`. Outros problemas de cadeia, como certificados expirados, ainda são rejeitados. |
| `MailSync:MaxConcurrentSyncs` | `1` | Quantas sincronizações de Conta podem ser executadas ao mesmo tempo. As vagas são preenchidas conforme ficam livres, consulte [Como as contas são agendadas](#-how-accounts-are-scheduled). `1` mantém as sincronizações sequenciais; aumente para paralelizar — atente-se aos limites de taxa do provedor e ao uso de recursos locais. |
| `MailSync:InterAccountDelaySeconds` | `0` | Atraso de escalonamento opcional em segundos aplicado ao final de cada tarefa de sincronização de Conta. Útil para evitar inícios em rajada quando `MaxConcurrentSyncs > 1`. `0` desativa isso. |
| `MailSync:MaxIssuesPerKind` | `20` | Quantos problemas de cada tipo um trabalho de sincronização lembra para a página da Conta — pastas que falharam, pastas ausentes e mensagens que falharam são contabilizados separadamente. Qualquer coisa além disso é contada, mas não mantida. `0` desativa o detalhamento e deixa apenas os contadores. |
| `MailSync:GlobalExcludedFolders` | _vazio_ | Pastas excluídas da Sincronização para cada Conta, aditivo à própria lista de cada Conta. Consulte [Pastas Excluídas](#-excluded-folders) abaixo. |
| `MailSync:ExcludeSubfolders` | `false` | Se uma entrada de exclusão também cobre as pastas abaixo daquela que ela nomeia, em ambas as listas. Consulte [Pastas Excluídas](#-excluded-folders) abaixo. |

> 💡 Tanto o intervalo de sincronização normal quanto o intervalo de sincronização completa podem ser sobrescritos por Conta na página **Criar/Editar Conta de E-mail**. Deixe os campos por Conta vazios para utilizar os padrões globais acima. Para remover uma Conta do agendador inteiramente, desative-a (desative a opção *Ativado* na página de Detalhes da Conta).

## 🚫 Pastas Excluídas {#excluded-folders}

As pastas podem ser excluídas da Sincronização de dois lugares, e os dois são **aditivos**: uma pasta é ignorada quando corresponde a **qualquer** uma das listas. Nenhuma pode reincluir o que a outra excluiu, portanto, adicionar uma entrada em qualquer lugar só pode remover pastas da sincronização.

| Origem | Escopo | Onde |
|--------|-------|-------|
| Lista de exclusão da Conta | Uma Conta | página *Create/Edit Mail Account* |
| `MailSync:GlobalExcludedFolders` | Todas as contas da instalação | `appsettings.json` ou `MailSync__GlobalExcludedFolders__<n>` |

A lista global é **vazia por padrão**, portanto, uma instalação que nunca a configura se comporta exatamente como antes. Ela existe para o caso em que muitas caixas de correio são importadas do mesmo servidor e a alternativa é manter uma lista de exclusão idêntica em cada Conta individual.

Ambas as listas usam as mesmas regras de correspondência, portanto, elas não podem divergir:

1. correspondência exata contra o caminho completo da pasta (`INBOX/Drafts`);
2. correspondência exata contra o próprio nome da pasta (`Drafts`), o que captura uma entrada digitada como o nome curto quando o servidor reporta um caminho com prefixo;
3. correspondência de sufixo de caminho, que captura variações de separador — `Drafts` também corresponde a `INBOX.Drafts` e `INBOX/Drafts` — e nomes com prefixo do servidor, como `[Provider]/Drafts`;
4. tudo abaixo da pasta que uma entrada nomeia, portanto `Archive` também cobre `Archive/Team` e `INBOX.Archive.Team`, sempre que `MailSync:ExcludeSubfolders` estiver habilitado (ele vem desativado por padrão, correspondendo ao comportamento anterior à existência da opção). Defina como `true` para excluir uma árvore de caixa de correio nomeando sua raiz em vez de cada pasta nela; com o padrão, uma entrada corresponde apenas à pasta que ela nomeia.

Todas as comparações não diferenciam maiúsculas de minúsculas. A regra de sufixo de caminho completo ancora no separador de caminho, portanto `Archive` não leva consigo uma pasta chamada `ArchiveWeek`. A comparação de nome não é ancorada da mesma forma: uma entrada curta também corresponde a qualquer pasta cujo próprio nome **termine com** ela, portanto `Archive` leva consigo uma pasta chamada `OldArchive`. Para excluir exatamente uma pasta entre outras com nomes semelhantes, insira seu caminho completo.

A Regra 4 ancora no separador da mesma forma que a regra 3, portanto ela abrange pastas inteiras e nunca parte de um nome: `Archive` cobre `Archive/Team`, enquanto uma pasta de e-mail chamada `Team Archive Review` permanece na sincronização. Os ancestrais são comparados apenas pelo caminho, portanto a comparação de nome não ancorada não é transmitida para os filhos de uma pasta. Um `.` conta como um separador onde quer que apareça, o que significa que em um servidor que delimita com `/`, uma pasta de nível superior literalmente chamada `Archive.ics` é lida como estando abaixo de `Archive`.

**Nenhum nome de pasta é excluído por padrão.** Quais nomes valem a pena listar depende inteiramente do servidor e seu idioma — uma árvore de caixa de correio que também contém pastas de calendário, contatos, tarefas e notas é um motivo comum para usar isso, mas o Mail Archiver não assume isso. Veja [Setup.md](Setup.md) para um exemplo de configuração.

Alterar qualquer uma das listas não remove nada que já foi arquivado. Execute uma [Full Sync](#-full-sync-resync) posteriormente se quiser confirmar se o Arquivo corresponde à seleção atual.

A exclusão se aplica em todos os lugares onde a lista de pastas é percorrida, não apenas ao arquivamento: uma pasta excluída também é ignorada pela passagem de exclusão no lado do servidor (veja abaixo), portanto uma entrada protege a pasta no servidor também.

---

## 🗑️ Exclusão no Lado do Servidor Durante a Sincronização {#server-side-deletion-during-sync}

Se uma Conta tiver `DeleteAfterDays` configurado (> 0), o Mail Archiver exclui mensagens mais antigas que o limite configurado do **servidor de e-mail** após cada sincronização:

- **IMAP**: `SearchQuery.SentBefore(now − DeleteAfterDays)` por Pasta, depois expunge.
- **M365 (Graph)**: `receivedDateTime lt (now − DeleteAfterDays)` por Pasta, depois delete.

As cópias arquivadas no Mail Archiver **não** são afetadas por isso – apenas a Caixa de correio no lado do servidor é reduzida. As Pastas em qualquer lista de exclusão ([Excluded Folders](#-excluded-folders)) são ignoradas por esta passagem de exclusão e permanecem intactas no servidor. Consulte [Retention Policies](RetentionPolicies.md) para o equivalente de Retenção local que controla por quanto tempo as cópias arquivadas são mantidas.

---

## 🛟 Recuperando mensagens que o servidor reporta como ausentes {#recovering-messages-the-server-reports-as-missing}

Alguns servidores recusam uma mensagem por meio da busca normal de UID e ainda retornam um documento MIME utilizável para uma busca simples de `BODY[]`. Isso foi observado em versões legadas do Exchange on-premises, onde a busca falha com:

```
MailKit.MessageNotFoundException: The IMAP server did not return the requested message.
```

Sem um mecanismo de fallback, tal mensagem é contada como um e-mail com falha e, como `LastSync` não é avançado enquanto uma Conta possui falhas, a Conta relê as mesmas mensagens em cada execução e nunca progride.

**O que o Mail Archiver faz:** exatamente uma tentativa adicional de busca para aquele UID, e apenas para este erro específico. Problemas de autenticação, perda de conexão, throttling e erros de análise não são afetados, e o comportamento de tentativa de reprocessamento transitório existente permanece inalterado. A tentativa é apenas de leitura: nenhuma mensagem é marcada como lida, nenhuma flag é alterada, nada é movido ou excluído. Conta como um sucesso apenas se os dados brutos realmente chegarem **e** forem analisados como uma mensagem MIME — qualquer coisa menos que isso permanece como um e-mail com falha. As mensagens recuperadas seguem então o caminho normal de Arquivo, incluindo a detecção de duplicatas, para que uma Sincronização completa repetida não as arquive duas vezes.

**Placeholders de erro do provedor:** o que o servidor retorna muitas vezes não é a mensagem original, mas um documento que o provedor gerou em seu lugar, por exemplo:

```
Subject: Retrieval using the IMAP4 protocol failed for the following message: 270198
From: Microsoft Exchange Server 2010

The server couldn't retrieve the following message: ...
```

Isso é arquivado exatamente como recebido e nunca é reescrito no remetente, assunto ou corpo citado dentro dele. O Mail Archiver não pode recuperar conteúdo que o próprio provedor se recusa a converter para MIME; o que ele preserva é a melhor representação que o servidor é capaz de expor, somada ao fato de que um placeholder é o que chegou. Cada um é registrado no nível `Warning` com Conta, Pasta, UID e assunto.

**Quando o fallback retorna vazio**, a mensagem permanece como um e-mail com falha exatamente como antes, e a tentativa é registrada em `Warning` em vez de passar silenciosamente — uma mensagem não recuperada nunca deve parecer arquivada. Caso um servidor venha a se comportar dessa maneira de forma consistente, o próximo passo documentado é buscar `BODY.PEEK[HEADER]` e `BODY.PEEK[TEXT]` separadamente e montá-los em um único documento MIME. Esse é um pedido genuinamente diferente, onde o fallback atual é o mesmo pedido lido de forma diferente. Isso não foi implementado deliberadamente: custa uma segunda viagem de ida e volta por mensagem e adiciona um estado de "cabeçalho chegou, texto não chegou" para definir, e nenhum servidor visto até agora precisa disso.

Ambas as contagens aparecem na linha do log de conclusão da Conta:

```
Sync completed for account: Example. New: 0, Failed: 0, Deleted: 0, Recovered: 25, Provider placeholders: 25, Failed folders: 0
```

`Recovered` conta as mensagens que o fallback resgatou; `Provider placeholders` é o subconjunto daquelas que resultaram em documentos de erro gerados pelo provedor. `Failed: 0` junto a eles é o objetivo do recurso — a Conta não está mais travada.

## 📁 Pastas que falham como um todo {#folders-that-fail-as-a-whole}

Uma mensagem pode falhar por si só, e uma pasta pode falhar como uma unidade — o servidor a lista, mas ao abri-la ou pesquisá-la, ocorre um erro. Alguns servidores anunciam pastas através de `LIST`/`LSUB` que então respondem `NO ... doesn't exist` em `EXAMINE`.

Estas são contadas separadamente, uma por pasta:

```
Sync completed for account: Example. New: 120, Failed: 0, Deleted: 0, Recovered: 0, Provider placeholders: 0, Failed folders: 2
```

`Failed folders: 2` significa que duas pastas não puderam ser sincronizadas de forma alguma. Isso **não** significa que qualquer mensagem específica falhou — quando uma pasta não pode ser aberta, nada se sabe sobre as mensagens nela contidas, portanto, nenhum número de mensagens falhas seria verídico.

**Por que este é um contador próprio.** Uma falha no nível da pasta costumava ser registrada como *mensagens* falhas, tantas quantas tivessem sido processadas naquela pasta até aquele momento. Esse número era inventado e sobrescrevia as falhas reais por mensagem da pasta. Uma pasta inacessível poderia, portanto, reportar centenas de mensagens falhas que, de fato, foram arquivadas perfeitamente bem.

**Efeito em `LastSync`, inalterado.** Uma pasta que falhou como um todo ainda impede que `LastSync` avance, exatamente como fazia quando era contada como mensagens falhas. Apenas o relatório mudou, não o comportamento: a Conta ainda tenta novamente a mesma janela no próximo ciclo. Isso é deliberado — uma sincronização incremental que passasse por uma pasta que nunca conseguiu ler nunca voltaria para buscar o e-mail nela contido.

Ambas as contagens são visíveis no nível `Information`, e o aviso que as nomeia é emitido sempre que `LastSync` é retido:

```
Not updating LastSync for account Example: 0 failed emails, 2 folders that could not be synced at all
```

### Pastas que sumiram, em oposição a pastas quebradas {#folders-that-are-gone-as-opposed-to-broken}

Uma pasta que o servidor lista e depois se recusa a abrir não é automaticamente uma falha. O motivo mais comum não é um erro de forma alguma: a RFC 3501 proíbe que um servidor remova um nome da lista de inscrições quando a Caixa de correio por trás dele é excluída, portanto, uma pasta à qual alguém se inscreveu em um cliente IMAP ainda é reportada pelo `LSUB` anos depois. A descoberta de pastas faz a união de `LIST` e `LSUB`, então esses nomes chegam à sincronização, e `EXAMINE` então responde `NO ... doesn't exist`.

Isso é uma resposta, não um erro. Não há nada para tentar novamente e nada para buscar, portanto, é contado separadamente e **não** retém `LastSync`:

```
Sync completed for account: Example. New: 120, Failed: 0, ..., Failed folders: 0, Missing folders: 16
```

Contá-la como uma falha interromperia a Conta permanentemente, porque uma pasta que não existe nunca voltará a existir. Foi exatamente o que aconteceu em uma Caixa de correio com 16 inscrições obsoletas: a Conta parou de avançar `LastSync` e não conseguiu se recuperar sozinha.

Todo o resto permanece como uma falha e continua retendo a Conta — falta de permissão, uma conexão interrompida, throttling, um erro de servidor. Esses podem ter sucesso na próxima execução.

`Missing folders: N` vale a pena ser tratado, embora seja inofensivo: significa que a Caixa de correio possui inscrições para pastas que não existem mais. Limpá-las é um `UNSUBSCRIBE` por nome, feito com qualquer cliente IMAP, e a sincronização deliberadamente **não** o faz — um arquivador não deve modificar a Caixa de correio que lê.

Apenas IMAP. O Microsoft Graph enumera pastas através da API, onde uma pasta excluída simplesmente não é retornada, portanto, a situação não pode ocorrer lá.

Aplica-se a ambos os provedores, IMAP e M365 (Graph).

---

## 🗓️ Como as contas são agendadas {#how-accounts-are-scheduled}

Um tick de segundo plano é executado uma vez por minuto. Ele carrega as contas habilitadas, calcula quais estão no prazo e inicia tantas delas quanto houver slots de sincronização livres: `MailSync:MaxConcurrentSyncs` delas no total.
Ele **não** espera pelas sincronizações que inicia. Qualquer coisa que não caiba é deixada para o próximo tick, que decide novamente do zero.

A próxima execução de cada conta é agendada quando sua sincronização **termina**, a partir daquele momento mais seu intervalo.
Uma conta cuja sincronização leva mais tempo do que seu intervalo está, portanto, no prazo novamente assim que terminar, mas nunca duas vezes ao mesmo tempo: uma conta que já está em execução é ignorada, não enfileirada.

Quando há mais contas no prazo do que slots disponíveis, a **mais atrasada vai primeiro**. Empates são desempatados pelo account id, de modo que um backlog seja processado de forma reproduzível.

Uma sincronização que termina acorda o agendador imediatamente, para que o loop não fique parado em seu minuto de tempo ocioso quando um slot já ficou livre: um backlog é processado sequencialmente mesmo com `MaxConcurrentSyncs: 1`, exatamente como o antigo loop de lote fazia, enquanto o minuto permanece apenas como o maior intervalo entre duas consultas à lista de contas.

Com mais de um slot, considere configurar `MailSync:TimeoutMinutes`, que é `0` (sem timeout) por padrão. Uma sincronização mantém seu slot enquanto estiver em execução, portanto, uma única conta que para de progredir reduz permanentemente os slots disponíveis para todo o resto. Um timeout encerra tal execução como uma pausa que mantém seus checkpoints, e o slot fica livre novamente no próximo tick.

> ℹ️ Antes disso, o tick coletava todas as contas no prazo e esperava por todas elas antes de olhar novamente. Uma grande mailbox, portanto, retinha todas as outras contas enquanto estivesse em execução: os slots ficavam livres, mas nada era reavaliado até que a última retornasse, então uma instalação com `MaxConcurrentSyncs: 10` e uma mailbox de seis horas efetivamente sincronizava tudo em um intervalo de seis horas. Contas que terminam rapidamente agora mantêm seu próprio intervalo, independentemente do que mais esteja em execução.

No desligamento, o serviço aguarda até 30 segundos pelas sincronizações ainda em andamento em vez de encerrar o processo sob uma sessão IMAP aberta. Elas não são canceladas; veja [Stopping a Sync Early](#-stopping-a-sync-early) para saber o que interrompe uma sincronização.

🔄 Sincronização de E-mail (Sincronização Rápida vs. Completa)

## ⏹️ Interrompendo uma Sincronização Antecipadamente {#stopping-a-sync-early}

Uma sincronização em execução para antes de ter percorrido todas as pastas por exatamente dois motivos: alguém
cancela o trabalho na página **Jobs**, ou o `MailSync:TimeoutMinutes` da conta expira. Ambos são
verificados em três pontos: antes de cada pasta, antes de cada lote e antes de cada mensagem individual,
de modo que nenhum deles precisa esperar que uma pasta grande termine.

O tempo limite (timeout) aplica-se **apenas a sincronizações agendadas**. Uma sincronização iniciada pela UI, a ação "Sync now"
ou uma resincronização completa, executa sem um tempo limite, portanto, uma sincronização manual longa nunca é interrompida.

Os dois encerram o trabalho de forma diferente, e a diferença importa:

| | Status do Job | `LastSync` | Checkpoints | Passagens de Retenção |
|---|---|---|---|---|
| Cancelado pela UI | `Failed`, com "Job was cancelled" | não avançado | mantido | pulado |
| Tempo limite de sincronização expirou | `Timed Out` | não avançado | mantido | pulado |

Um tempo limite é uma **pausa, não uma falha**. A sincronização para onde está, mantém o que foi arquivado,
deixa `LastSync` intacto e pula as passagens de Retenção no servidor e local, porque executar
essas passagens invalidaria o propósito de limitar o tempo de execução. A próxima execução agendada retoma a partir do checkpoint.

### Checkpoints {#checkpoints}

O progresso é registrado por conta e pasta em `mail_archiver.SyncCheckpoints`: o UID da última
mensagem arquivada naquela pasta, junto com o UIDVALIDITY da pasta naquele momento. Cada
instalação os escreve; eles costumavam estar vinculados ao `BandwidthTracking:Enabled`, o que significava que uma
sincronização interrompida só poderia retomar onde aquele recurso não relacionado por acaso estivesse ativado. Os
checkpoints são descartados assim que uma conta é concluída sem falhas.

Uma pasta retomada executa **exatamente a mesma pesquisa** que executaria sem um checkpoint. Apenas os
UIDs no nível ou abaixo da marca d'água (watermark) são descartados do resultado posteriormente, de modo que a janela de pesquisa nunca
se mova e nenhuma mensagem possa ficar de fora dela.

A marca d'água para de avançar assim que uma mensagem naquela pasta falha. As mensagens são percorridas em ordem de UID ascendente, portanto, uma marca d'água acima de um UID que falhou informaria à próxima execução que a mensagem que falhou já está arquivada e ela nunca seria tentada novamente, o que é exatamente o que o `LastSync` retido existe para forçar. Tudo acima da falha é, portanto, lido novamente na próxima vez; isso custa uma releitura e a verificação de duplicatas a absorve.

O checkpoint é ignorado, e a pasta é lida na íntegra, sempre que não for possível comprovar que se aplica:
nenhum UID registrado ainda, nenhum UIDVALIDITY registrado, ou um UIDVALIDITY que não corresponde mais à pasta.
O último caso significa que o servidor renumerou a Caixa de correio, então o UID armazenado nomeia uma mensagem diferente.
Reler uma pasta custa tempo e é absorvida pela verificação de duplicatas; pular uma causaria a perda silenciosa de e-mails, portanto, cada caso duvidoso é lido na íntegra.

O provedor Graph API não escreve checkpoints de UID, porque o Graph API não possui um equivalente aos
UIDs do IMAP. Uma sincronização do M365 com tempo limite ou limite de largura de banda "retoma" apenas no sentido de que `LastSync` não é
avançado, portanto, a próxima execução relê toda a janela e a verificação de duplicatas absorve a sobreposição.

> ℹ️ Antes disso, o checkpoint armazenava o **Cabeçalho Date** da última mensagem arquivada e o alimentava
> na pesquisa de pasta, que o servidor responde por INTERNALDATE, um relógio diferente que pode ter
> anos de diferença em e-mails migrados, enquanto as mensagens são processadas em ordem de UID em vez de ordem de data.
> Ambos os descompassos poderiam mover a janela de pesquisa para além de e-mails que nunca haviam sido arquivados. O mesmo caminho
> é usado quando uma sincronização pausa em um limite de largura de banda, de modo que a retomada também é corrigida por esta mudança.

### Grandes Caixas de correio e o tempo limite {#large-mailboxes-and-the-timeout}

Uma primeira sincronização completa de uma Caixa de correio com 150.000 mensagens roda por horas, e um tempo limite menor que
isso a interromperia todas as vezes. Ela retoma a partir de seu checkpoint em vez de começar do zero, mas a
conta não alcançará um estado concluído e, portanto, não avançará `LastSync`, até que uma execução percorra todo o caminho. Revise o valor para suas Caixas de correio e defina-o como `0` se você preferir não ter nenhum tempo limite.

---

## 👀 Observando a Sincronização {#observing-the-sync}

### A página da Conta responde "o que a última execução fez" {#the-account-page-answers-what-did-the-last-run-do}

Cada conta de e-mail possui um card de **Última Execução de Sincronização** mostrando a execução que terminou mais recentemente: quando terminou, quanto tempo levou, quantas mensagens processou e quantas eram novas. Ele sobrevive à Retenção de job de 24 horas, portanto, uma Caixa de correio que esteve quieta o dia todo ainda tem uma resposta — apenas um reinício a limpa, e o card informa isso em vez de fingir que a Conta está bem.

Quando algo deu errado, o card o lista, agrupado e orçado por tipo:

- **Pastas que não puderam ser lidas** — a Pasta falhou como uma unidade. Retém `LastSync`.
- **Pastas que o servidor não possui** — relatado pela descoberta, negado na abertura. Geralmente assinaturas remanescentes de Pastas excluídas; não retém `LastSync`. Veja [Pastas que sumiram](#folders-that-are-gone-as-opposed-to-broken).
- **Mensagens que não puderam ser arquivadas** — com Pasta, assunto, UID e a própria redação do servidor.

Cada grupo é limitado por `MailSync:MaxIssuesPerKind` e relata o que não coube como "e N mais", para que uma inundação de um tipo não enterre os outros. Quando `LastSync` foi retido, o card também diz isso, em uma frase, porque é essa a pergunta que um timestamp antigo realmente levanta.

A lista de Contas marca as Contas cuja última execução relatou problemas, ao lado do timestamp. Deliberadamente apenas essas: um check em cada linha seria ruído e invalidaria o propósito do marcador.

- **Página de Detalhes da Conta**: Mostra o timestamp atual de `LastSync` e o job de sincronização ativo (Pasta, contagem processada, contagem de novas, contagem de falhas). O botão **Full Resync** está localizado aqui.
- **Logs**: O progresso da Sincronização é registrado no nível `Information`. No Docker:
  ```bash
  docker compose logs -f mailarchive-app | grep -i sync
  ```
  Veja o [Guia de Logs do Docker Compose](DockerComposeLogs.md) para dicas de filtragem de logs.
- **Rate limiting**: Quando uma sincronização é pausada devido a limites de largura de banda, a Conta mostra o status "Rate-Limited" e retoma automaticamente após a janela de reset. Veja [Rate Limit Handling](RateLimitHandling.md).
- **Timeouts**: Uma sincronização interrompida por `MailSync:TimeoutMinutes` mostra "Timed Out" e retoma de seu checkpoint na próxima execução. Veja [Stopping a Sync Early](#-stopping-a-sync-early).

---

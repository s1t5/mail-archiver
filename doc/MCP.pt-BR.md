# MCP Server (Model Context Protocol) {#mcp-server-model-context-protocol}

O Mail Archiver fornece um **servidor MCP (Model Context Protocol)** opcional que expõe o e-mail arquivado para agentes de IA por meio do transporte Streamable HTTP. Ele espelha a [REST API](API.md) de apenas leitura: mesmos dados, mesmo modelo de permissão por usuário, mesmo registro de acesso — apenas empacotado como ferramentas MCP em vez de endpoints REST, para que um agente LLM possa descobri-las e chamá-las diretamente.

O objetivo é permitir que um agente de IA trabalhe com e-mails arquivados **sem nunca expor credenciais da Caixa de correio ou falar com o provedor de e-mail.** Uma chave de API por usuário com escopo limitado é uma capacidade para *usar o Arquivo*, não uma credencial para *ser a Caixa de correio* — ela herda apenas as permissões da Caixa de correio de seu proprietário, pode ser revogada instantaneamente sem tocar na Conta de e-mail subjacente, e cada chamada cai no registro de acesso.

> ⚠️ **O servidor MCP é desativado por padrão.** Ele deve ser explicitamente habilitado na configuração (veja [Enabling the MCP server](#enabling-the-mcp-server)). Quando desativado, o endpoint `/mcp` retorna `404 Not Found`.

O servidor MCP é **apenas leitura por design** para o Arquivo: ele expõe ferramentas para listar contas, listar pastas, pesquisar mensagens, ler uma mensagem e baixar um Anexo. Ele nunca cria, modifica ou exclui dados arquivados. A única exceção é a ferramenta de escrita opcional `create_draft`, controlada por `Mcp:AllowDraftCreation` (desativada por padrão), que armazena um novo rascunho em uma pasta de rascunhos de uma Caixa de correio ativa e nunca envia nada.

## O que um agente de IA pode fazer com o Mail Archiver MCP {#what-an-ai-agent-can-do-with-the-mail-archiver-mcp}

Com uma chave de API com escopo definido, um agente obtém todo o Arquivo como um conjunto de ferramentas de descoberta, sem senha de Caixa de correio, sem acesso IMAP ou Graph, sem código de integração personalizado. Tarefas típicas, de ponta a ponta:

| Tarefa | Fluxo de trabalho do agente |
| --- | --- |
| Encontrar qualquer coisa | `list_accounts` depois `search_emails` por texto completo, intervalo de datas, Conta, Pasta ou direção, depois `get_email` para o corpo completo. |
| Responder perguntas sobre e-mails | Pesquisar, ler os resultados e resumir a partir dos corpos de texto e HTML arquivados, com remetente, destinatários e datas anexados. |
| Rastrear faturas e lembretes | Escanear faturas, lembretes e avisos de pagamento, extrair datas de vencimento e valores, e entregá-los a um sistema de calendário ou tarefas. |
| Rastrear compromissos | Escanear confirmações de compromisso, extrair data e hora, e criar entradas de calendário com lembretes. |
| Trabalhar com anexos | `get_email` lista metadados do Anexo, `get_attachment` retorna os bytes como base64, por exemplo, para ler uma fatura em PDF ou um convite de calendário. |
| Forense e verificações de confiança | `get_email_eml` reconstrói a mensagem a partir dos campos arquivados, `get_email_raw` retorna o original armazenado exatamente como recebido, para que as verificações DKIM, SPF e ARC realmente funcionem. |
| Redigir uma resposta | `list_folders` para identificar a Pasta de rascunhos, `get_email` para o original, então `create_draft` armazena um rascunho de resposta em thread na Caixa de correio ativa para um humano revisar e enviar. Nada é enviado automaticamente. |
| Auditar o que o agente fez | Cada chamada é escrita no log de acesso com o nome de usuário proprietário, visível na página de Logs ao lado da atividade REST e web-UI. |

Em resumo: o Arquivo permanece como a única fonte de verdade, o agente o lê por meio de ferramentas em vez de abrir a Caixa de correio, e a única coisa que ele pode escrever de volta é um rascunho que um humano ainda precisa enviar.

## Sumário {#table-of-contents}

- [O que um agente de IA pode fazer com o Mail Archiver MCP](#what-an-ai-agent-can-do-with-the-mail-archiver-mcp)
- [Habilitando o servidor MCP](#enabling-the-mcp-server)
- [Autenticação](#authentication)
- [Transporte e endpoint](#transport-and-endpoint)
- [Ferramentas](#tools)
  - [list_accounts](#list_accounts)
  - [list_folders](#list_folders)
  - [search_emails](#search_emails)
  - [get_email](#get_email)
  - [get_attachment](#get_attachment)
  - [get_email_eml](#get_email_eml)
  - [get_email_raw](#get_email_raw)
  - [create_draft](#create_draft)
- [Limitação de taxa](#rate-limiting)
- [Registro de acesso](#access-logging)
- [Conectando um agente](#connecting-an-agent)
- [Orientações de segurança para exposição na internet](#security-guidance-for-internet-exposure)

## Habilitando o servidor MCP {#enabling-the-mcp-server}

O servidor MCP é configurado na seção `Mcp` de `appsettings.json` (ou nas variáveis de ambiente equivalentes, ex: `Mcp__Enabled=true`):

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

| Configuração | Padrão | Descrição |
| --- | --- | --- |
| `Enabled` | `false` | Interruptor mestre. Quando `false`, o endpoint `/mcp` retorna `404`. |
| `AllowAttachmentDownloads` | `true` | Quando `false`, `get_attachment` retorna um erro em vez de bytes de anexo. Metadados sobre anexos ainda são retornados por `get_email`. |
| `DefaultPageSize` | `20` | Tamanho da página usado por `search_emails` quando o chamador omite `pageSize`. |
| `MaxResults` | `100` | Limite superior para o tamanho da página `search_emails`; valores maiores são limitados. |
| `MaxAttachmentBytes` | `10000000` | Tamanho máximo de anexo (em bytes) que `get_attachment` retornará inline como base64; anexos maiores são recusados. |
| `AllowMessageDownloads` | `true` | Quando `false`, `get_email_eml` e `get_email_raw` retornam um erro em vez da mensagem. Uma mensagem completa carrega seus anexos, portanto, **tanto** este interruptor quanto `AllowAttachmentDownloads` devem estar `true`; desativar qualquer um deles desativa ambas as ferramentas. |
| `MaxMessageBytes` | `10000000` | Tamanho máximo de mensagem (em bytes) que `get_email_eml` e `get_email_raw` retornarão inline; mensagens maiores são recusadas. |
| `AllowDraftCreation` | `false` | Interruptor mestre para a ferramenta de escrita `create_draft`. Desativado por padrão: rascunhos caem em uma Caixa de correio ativa, não no Arquivo. |
| `MaxDraftBytes` | `10000000` | Limite superior para o corpo aceito por `create_draft`; corpos maiores são recusados. |
| `RateLimitPerMinute` | `120` | Orçamento de requisição de janela fixa por chave de API por minuto (veja [Rate limiting](#rate-limiting)). |

## Autenticação {#authentication}

O servidor MCP autentica-se com as **mesmas chaves de API por usuário da API REST**, enviadas como um token de portador (bearer token):

```
Authorization: Bearer ma_<43 url-safe base64 characters>
```

As chaves de API são criadas e gerenciadas na interface web em **API Keys**. Uma chave herda exatamente as permissões do usuário que a possui (um administrador vê todas as contas; um usuário restrito vê apenas suas contas atribuídas). As chaves podem ser revogadas ou expiradas independentemente das contas de e-mail subjacentes. Consulte a [seção de autenticação da API REST](API.md#authentication) para o ciclo de vida completo da chave e o modelo de permissão — as chaves MCP não são um repositório de credenciais separado.

Quando o servidor MCP está desativado, ou nenhum token de portador válido é apresentado, o endpoint retorna `404` / `401` respectivamente (ele nunca redireciona para a página de login).

## Transport e endpoint {#transport-and-endpoint}

O servidor MCP utiliza o transporte **Streamable HTTP** e é montado em:

```
POST /mcp
```

Ele é executado em modo **stateless** (uma requisição JSON-RPC por requisição HTTP), que é o modo recomendado para servidores que não precisam de requisições de servidor para cliente, como sampling ou elicitation. As ferramentas são descobertas via a requisição padrão MCP `tools/list` e chamadas via `tools/call`.

## Ferramentas {#tools}

### list_accounts {#list_accounts}

Lista as contas de e-mail que a chave de API atual tem permissão para acessar. Retorna
`id`, `name`, `emailAddress`, `provider`, `isEnabled` e `lastSync`.

**Parâmetros:** nenhum.

**Resultado:** array de objetos de conta. Use o `id` retornado com `list_folders`
e `search_emails`.

### list_folders {#list_folders}

Lista a árvore de pastas de uma única Conta de e-mail, com contagens de e-mails por pasta.

**Parâmetros:**

| Name | Type | Required | Description |
| --- | --- | --- | --- |
| `accountId` | integer | yes | O id da Conta de e-mail (de `list_accounts`). |

**Resultado:** array de objetos de pasta, cada um com `name`, `fullPath`, `totalCount`,
`level` e `children` recursivo. Retorna uma lista vazia se a Conta não
existir ou se a chave não estiver autorizada para ela.

### search_emails {#search_emails}

Pesquisa e-mails arquivados por consulta de texto completo, intervalo de datas, Conta, Pasta e direção.

**Parâmetros:**

| Nome | Tipo | Obrigatório | Descrição |
| --- | --- | --- | --- |
| `q` | string | não | Consulta de pesquisa de texto completo (assunto, corpo, de/para). |
| `from` | string (ISO-8601) | não | Filtro de data/hora UTC enviado em ou após. |
| `to` | string (ISO-8601) | não | Filtro de data/hora UTC enviado em ou antes de. |
| `accountId` | integer | não | Restringe a um único ID de Conta de e-mail. |
| `folder` | string | não | Restringe a um caminho completo de uma única Pasta (ex: `INBOX`). |
| `direction` | string | não | `incoming` ou `outgoing`. |
| `page` | integer | não | Número da página baseado em 1 (padrão `1`). |
| `pageSize` | integer | não | Tamanho da página; limitado a `[1, MaxResults]`. `0` usa `DefaultPageSize`. |
| `sortBy` | string | não | `sentdate` (padrão), `receiveddate`, `subject`, `from`, `to`. |
| `sortOrder` | string | não | `asc` ou `desc` (padrão `desc`). |

**Resultado:** um objeto paginado com `items` (array de resumos de e-mail), `page`,
`pageSize`, `totalItems`, `totalPages`. Cada resumo carrega `id`, `accountId`,
`subject`, `from`, `to`, `sentDate`, `isOutgoing`, `hasAttachments` e
`folderName`. Passe um `id` retornado para `get_email` para obter o corpo completo e a lista de Anexo.

### get_email {#get_email}

Busca o conteúdo completo de um único e-mail arquivado.

**Parâmetros:**

| Nome | Tipo | Obrigatório | Descrição |
| --- | --- | --- | --- |
| `id` | integer | sim | O id do e-mail arquivado (de `search_emails`). |

**Resultado:** um único objeto de e-mail com todos os campos de resumo mais `cc`, `bcc`,
`receivedDate`, `messageId`, `textBody`, `htmlBody` e `attachments` (array de
`{ id, fileName, contentType, size }`) e `hasRawMessage` (se
`get_email_raw` pode retornar o original). Retorna `null` se o e-mail não
existir ou se a chave não estiver autorizada para sua Conta.

### get_attachment {#get_attachment}

Baixa um único Anexo de e-mail como um blob base64.

**Parâmetros:**

| Nome | Tipo | Obrigatório | Descrição |
| --- | --- | --- | --- |
| `id` | integer | sim | O id do e-mail arquivado ao qual o Anexo pertence. |
| `attachmentId` | integer | sim | O id do Anexo (de `attachments` de `get_email`). |

**Resultado:** um objeto com `id`, `emailId`, `fileName`, `contentType`, `size`
e `base64Data` (os bytes brutos do Anexo, codificados em base64). A ferramenta retorna um
erro quando `Mcp:AllowAttachmentDownloads=false`, quando o Anexo excede
`Mcp:MaxAttachmentBytes`, ou quando a chave não está autorizada para a
Conta do e-mail.

### get_email_eml {#get_email_eml}

Retorna um e-mail como uma mensagem RFC 5322 completa (`.eml`), reconstruída a partir dos campos do Arquivo: os cabeçalhos armazenados (`Received`, `Authentication-Results`, `X-Spam-*`, …), corpos e Anexos. Funciona para cada e-mail arquivado, mas o resultado não é byte a byte idêntico ao que foi recebido, portanto, as assinaturas DKIM não serão verificadas contra ele — use [`get_email_raw`](#get_email_raw) para isso. Espelha `GET /api/v1/emails/{id}/eml`.

**Parâmetros:**

| Nome | Tipo | Obrigatório | Descrição |
| --- | --- | --- | --- |
| `id` | integer | sim | O id do e-mail arquivado (de `search_emails`). |

**Resultado:** um objeto com `emailId`, `kind` (`eml`), `source` (`null`), `sha256`, `size`, `encoding` e `content`. `content` é o texto da mensagem quando `encoding` é `utf-8`, e a mensagem em base64 quando `encoding` é `base64` (mensagens que não são UTF-8 válidas, portanto nenhum byte é alterado). A ferramenta retorna um erro quando `Mcp:AllowMessageDownloads=false`, quando a mensagem excede `Mcp:MaxMessageBytes`, ou quando a chave não está autorizada para a Conta do e-mail.

### get_email_raw {#get_email_raw}

Retorna a mensagem original exatamente como recebida, para análise de spam,
verificações DKIM/SPF/ARC ou perícia forense. Disponível apenas quando a original foi armazenada no
momento do Arquivo (`RawMessages:Enabled`, veja
[Original Message Storage Settings](Setup.md#-original-message-storage-settings));
`get_email` o reporta como `hasRawMessage`. Espelha
`GET /api/v1/emails/{id}/raw`.

**Parâmetros:**

| Nome | Tipo | Obrigatório | Descrição |
| --- | --- | --- | --- |
| `id` | integer | sim | O id do e-mail arquivado (de `search_emails`). |

**Resultado:** o mesmo objeto que `get_email_eml` com `kind` `raw`, `source` definido
como a forma como a original foi capturada (`imap`, `graph`, `eml-file` — cópias exatas —
ou `serialized`, reescrito pelo parser com as quebras de linha normalizadas para CRLF)
e `sha256` o checksum registrado no momento do Arquivo. Retorna os mesmos erros que
`get_email_eml`, e um erro quando nenhum original está armazenado para o e-mail.

Os bytes são lidos de onde quer que tenham sido armazenados — o banco de dados ou um arquivo,
dependendo de `RawMessages:Storage` no momento do Arquivo (veja
[Storage backend](RawMessages.md#storage-backend)). Com
`RawMessages:FileSystem:VerifyChecksumOnRead` (padrão `true`) o arquivo é
re-hasheado antes de ser retornado; uma mensagem cujo conteúdo não corresponde mais ao
checksum registrado é recusada com um erro em vez de ser retornada.

### create_draft {#create_draft}

Cria uma mensagem de rascunho na pasta de rascunhos de uma Caixa de correio ativa. Esta é a única ferramenta de escrita. Ela nunca envia e-mails: o rascunho aguarda na Caixa de correio para que um humano o revise, edite e envie.

Fluxo de trabalho para um agente respondendo a um e-mail arquivado:

1. Chame `list_accounts` para encontrar a Conta.
2. Chame `list_folders` para essa Conta e escolha a Pasta marcada como rascunhos (pasta de rascunhos bem conhecida, IMAP special-use `\Drafts`, ou um nome como `Drafts` / `Entwürfe`). Nunca escolha `INBOX` ou uma pasta de enviados.
3. Chame `get_email` para o e-mail original.
4. Componha a resposta e chame `create_draft` com a Pasta de rascunhos escolhida.

O servidor revalida a Pasta proposta em relação à lista de Pastas ativas e rejeita Pastas que não sejam de rascunho com a lista de candidatos. Com `originalEmailId`, o assunto assume por padrão `Re: <original subject>` e `In-Reply-To` / `References` apontam para o original. O rascunho é anexado com a flag de rascunho no IMAP (`AppendAsync` com `MessageFlags.Draft`) e criado com `IsDraft=true` no Microsoft Graph. A Pasta de rascunhos nunca é criada automaticamente; se nenhuma existir, a chamada retorna um erro com os candidatos. Rascunhos criados desta forma podem ser sincronizados de volta para o Arquivo na próxima Sincronização, a menos que a Pasta seja excluída.

**Parâmetros:**

| Nome | Tipo | Obrigatório | Descrição |
| --- | --- | --- | --- |
| `accountId` | integer | sim | ID da Conta de e-mail de `list_accounts`. |
| `draftFolder` | string | sim | Caminho completo da Pasta de rascunhos conforme retornado por `list_folders`. |
| `to` | string | sim | Endereços dos destinatários, separados por vírgula. |
| `cc` | string | não | Endereços dos destinatários em CC, separados por vírgula. |
| `subject` | string | não | Padrão para `Re: <original subject>` quando `originalEmailId` é fornecido. |
| `body` | string | sim | Corpo do rascunho, até `Mcp:MaxDraftBytes`. |
| `bodyIsHtml` | boolean | não | `true` quando `body` é HTML, padrão `false`. |
| `originalEmailId` | integer | não | ID do e-mail arquivado de `get_email` para responder. |

**Resultado:** `{ success, provider, accountId, draftFolder, messageId, error, candidates }`.
`candidates` lista as Pastas de rascunhos detectadas quando a Pasta proposta foi rejeitada ou nenhuma foi encontrada. O sucesso é registrado na página **Logs** como `DraftCreated`. Controlado por `Mcp:AllowDraftCreation` (padrão `false`); o acesso à Conta possui o mesmo escopo por usuário que as ferramentas de leitura. Contas IMPORT e anexos não são suportados.

## Rate limiting {#rate-limiting}

O servidor MCP possui sua própria política de limite de taxa de janela fixa (`"Mcp"`), particionada pelo prefixo da API-key não secreto (primeiros 11 caracteres do token `ma_...`), revertendo para o IP do cliente quando nenhum bearer token está presente. O orçamento é configurado via `Mcp:RateLimitPerMinute` (padrão `120` por minuto). Quando excedido, o endpoint retorna `429 Too Many Requests` com um cabeçalho `Retry-After`. Isso é independente da política de limite de taxa da REST API.

## Registro de acesso {#access-logging}

Cada chamada de ferramenta é registrada através do mesmo `IAccessLogService` que a REST API, com o nome de usuário proprietário e o tipo de acesso correspondente (`Search`, `Open`, `Download`). A atividade do MCP é, portanto, visível na página **Logs** ao lado da atividade da REST API e da web-UI, para um único registro de auditoria.

## Conectando um agente {#connecting-an-agent}

O servidor MCP utiliza o transporte padrão MCP Streamable HTTP, portanto, qualquer cliente MCP que suporte HTTP pode se conectar. A URL é a URL base da aplicação mais `/mcp`, por exemplo, `http://localhost:5179/mcp`, e a chave de API é fornecida via o cabeçalho `Authorization: Bearer ma_...`.

Para agentes configurados via o JSON padrão de cliente MCP, uma entrada se parece com:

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

## Orientações de segurança para exposição à internet {#security-guidance-for-internet-exposure}

O servidor MCP foi projetado de modo que, com os padrões e o endurecimento abaixo aplicados, o e-mail arquivado não possa sair do sistema sem uma chave API válida por usuário que tenha sido explicitamente emitida para uma Conta. Os pontos abaixo são uma **leitura obrigatória antes de expor `/mcp` à internet**.

### Obrigatório (bloquear exploração / exfiltração de dados) {#mandatory-block-exploitation-data-exfiltration}

1. **Apenas HTTPS.** Termine o TLS na borda (proxy reverso). Uma chave API do tipo bearer sobre HTTP simples pode ser interceptada e reutilizada.
2. **Mantenha `Mcp:Enabled=false` a menos que você realmente o utilize.** Quando desativado, `/mcp` retorna `404` e nenhum caminho de código é alcançável; este é o padrão seguro e o estado seguro para implantações que não precisam de acesso de agentes de IA.
3. **O limite de taxa (rate limiting) é aplicado no endpoint.** A política `"Mcp"` (`Mcp:RateLimitPerMinute`, padrão `120`) é aplicada no endpoint `/mcp` mapeado. Ela é particionada pelo prefixo da chave API não secreto (primeiros 11 caracteres do token `ma_...`) ou pelo IP do cliente quando nenhum token bearer está presente. **Reduza `RateLimitPerMinute`** para exposição à internet (ex: `30`–`60`) — chamadas de ferramentas MCP são mais pesadas que chamadas REST e o endpoint não deve ser deixado com um orçamento alto quando clientes não confiáveis podem alcançá-lo.
4. **O `X-Forwarded-For` de proxy reverso deve ser confiado com cuidado.** O limitador de taxa recorre ao `RemoteIpAddress`, que sob um proxy é o IP do proxy, a menos que o `UseForwardedHeaders` receba o IP real do cliente. Certifique-se de que seu proxy configure o `X-Forwarded-For` corretamente e que apenas seu proxy possa configurá-lo; caso contrário, um invasor pode forjar a partição do limite de taxa.
5. **Não coloque `/mcp` atrás de um cache de CDN.** As respostas MCP são JSON-RPC por requisição e nunca devem ser armazenadas em cache — o cache quebraria o protocolo e vazaria o resultado de um usuário para outro. Marque `/mcp` como não cacheável na borda (`Cache-Control: no-store`).

### Higiene da chave API (bloquear acesso não autorizado) {#api-key-hygiene-block-unauthorized-access}

6. **Emita chaves dedicadas e de curta duração para agentes MCP.** Uma única chave `ma_...` é válida tanto para `/api` quanto para `/mcp`; não há escopo por protocolo hoje. Portanto:
   - Crie uma **chave separada por agente** (não reutilize uma chave de script de relatório para um agente LLM externo).
   - Sempre defina um `ExpiresAt` curto e faça a rotação; revogue imediatamente quando o agente for desativado.
   - Prefira chaves pertencentes a um **usuário restrito (não administrador)** cujas únicas Contas atribuídas sejam as que o agente precisa. Uma chave de administrador concede visibilidade a *todas* as Contas de e-mail; uma chave restrita limita o raio de alcance.
7. **Trate a chave API como uma senha.** Ela é uma credencial bearer. Nunca a incorpore em código do lado do cliente, nunca a registre em logs, nunca a envie para um repositório. Coloque-a no armazenamento de segredos do cliente MCP e faça a rotação em caso de suspeita de comprometimento.
8. **Auditoria na página de Logs.** Cada chamada de ferramenta é registrada em `AccessLogs` (`Search`, `Open`, `Download`) sob o usuário proprietário. Revise periodicamente a atividade do MCP em busca de padrões inesperados (picos de volume, leituras fora do horário, downloads em massa).

### Modelo de confiança para dados retornados (bloquear danos a jusante) {#trust-model-for-returned-data-block-downstream-harm}

9. **Corpos de e-mail e Anexos são conteúdos não confiáveis**, exatamente como eram quando chegaram na Caixa de correio. Eles podem conter malware, links de phishing ou HTML/JavaScript ativo.
   - `get_email` retorna `htmlBody` **bruto e sem sanitização**. **Não** o renderize para um humano sem sanitização (DOMPurify / `HtmlSanitizer` / um sandbox). Renderizar HTML arquivado bruto é um vetor de stored-XSS.
   - `get_attachment` retorna os bytes brutos com o `contentType` original. **Não** abra ou execute automaticamente Anexos; trate o campo `contentType` como metadados não confiáveis, não como uma instrução segura.
   - `get_email_eml` e `get_email_raw` retornam a mensagem completa, incluindo cada Anexo. As mesmas regras se aplicam a cada uma de suas partes.
10. **Não permita que o agente realize ações de escrita baseadas no conteúdo do e-mail sem confirmação.** Um e-mail malicioso pode conter texto de injeção de prompt direcionado ao LLM consumidor. Aplique Permissões e confirmação na própria lógica do agente — o prompt do sistema não é uma fronteira de segurança.

### Recomendações de defesa em profundidade {#defense-in-depth-recommendations}

11. **Restrinja `/mcp` na camada de rede** quando viável (ex: permitir apenas o IP / intervalo de VPN do host do agente no proxy reverso), além da autenticação por chave API. Este é o controle individual mais eficaz para exposição à internet.
12. **Reduza `Mcp:AllowAttachmentDownloads` para `false`** se seus agentes não precisarem de bytes de Anexo — a exfiltração de Anexos é o caminho de dados de maior volume. Metadados (nome do arquivo, tipo de conteúdo, tamanho) ainda são retornados via `get_email`.
13. **Reduza `Mcp:MaxAttachmentBytes`** para o menor valor que seus agentes realmente precisem (padrão `10000000` ≈ 10 MB). Isso limita a maior resposta única que uma chave API pode buscar por requisição. O mesmo vale para `Mcp:MaxMessageBytes`, ou defina `Mcp:AllowMessageDownloads` para `false` quando os agentes não precisarem de mensagens completas.
14. **Reduza `Mcp:MaxResults` e `Mcp:DefaultPageSize`** para limitar o maior resultado de busca que uma chave API pode buscar por requisição (padrão `100` / `20`).
15. **Monitore `AccessLogs` e rejeições de limite de taxa** (`429`) operacionalmente. Um pico repentino de um único prefixo de chave é um sinal para revogar essa chave.

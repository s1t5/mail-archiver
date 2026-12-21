# 📬 SMTP Ingest {#smtp-ingest}

[← Voltar para o Índice da Documentação](index.md)

## 📋 Visão Geral {#overview}

O SMTP ingest permite que um servidor de e-mail upstream (Postfix, Mailcow, Exchange, ...) **envie** (push) e-mails para o Mail Archiver via SMTP, em vez de o Mail Archiver realizar o polling de caixas de correio via IMAP. É um listener SMTP integrado que aceita mensagens, mapeia os destinatários do envelope para contas de Arquivo e arquiva a mensagem através do mesmo caminho que a Sincronização IMAP e Microsoft Graph utilizam.

O listener **nunca envia e-mail**. Ele não possui fila de saída nem relay. Mensagens sem uma conta correspondente e mensagens que não podem ser analisadas são aceitas com `250` e descartadas, para que uma cópia em BCC nunca possa retornar ao remetente original ou iniciar um loop de e-mail. Apenas uma falha temporária no banco de dados é respondida com `451`, o que faz com que o servidor upstream tente novamente mais tarde.

O SMTP ingest é **desativado por padrão**.

## ⚙️ Configuração {#configuration}

Adicione a seção ao `appsettings.json` ou defina as variáveis de ambiente no seu arquivo compose. Endpoints são uma lista; repita as chaves `Endpoints__N__...` para mais de um socket de escuta.

```yaml
services:
  mailarchiver:
    environment:
      SmtpIngest__Enabled: "true"
      SmtpIngest__Endpoints__0__Address: "0.0.0.0"
      SmtpIngest__Endpoints__0__Port: "2525"
    ports:
      - "2525:2525"
```

| Configuração | Padrão | Significado |
|---------|---------|---------|
| `SmtpIngest__Enabled` | `false` | Ativa o listener. |
| `SmtpIngest__Endpoints__N__Address` | `127.0.0.1` | Interface para vincular. Use `0.0.0.0` quando o MTA for executado em outro container. |
| `SmtpIngest__Endpoints__N__Port` | `2525` | Porta de escuta. |
| `SmtpIngest__Endpoints__N__ImplicitTls` | `false` | `false` com um certificado oferece **STARTTLS**; `true` espera TLS desde o primeiro byte (SMTPS). |
| `SmtpIngest__Endpoints__N__CertificatePath` | vazio | Caminho para um certificado PFX/PKCS#12. Sem ele, a porta é texto simples. |
| `SmtpIngest__Endpoints__N__CertificatePassword` | vazio | Senha do arquivo PFX. |
| `SmtpIngest__MaxMessageSizeMb` | `100` | Maior mensagem aceita. Mensagens maiores são rejeitadas durante a transação SMTP. |
| `SmtpIngest__DefaultFolder` | `INBOX` | Nome da Pasta armazenada no e-mail arquivado. |
| `SmtpIngest__AcceptUnknownRecipients` | `true` | `true`: aceita e descarta um destinatário não mapeado com `250`. `false`: rejeita no RCPT com `550`. |
| `SmtpIngest__RequireAuthentication` | `false` | Requer AUTH com as credenciais abaixo. **Necessita de um certificado em cada endpoint**, veja [Authentication needs TLS](#authentication-needs-tls). |
| `SmtpIngest__Username` / `SmtpIngest__Password` | vazio | Credencial única aceita quando a autenticação é necessária. |
| `SmtpIngest__DeliveryLogRetentionDays` | `30` | Idade na qual as linhas no log de entrega são removidas pela manutenção diária do banco de dados. `0` as mantém para sempre. |

Para TLS, monte o certificado no container e aponte `CertificatePath` para ele, por exemplo `SmtpIngest__Endpoints__0__CertificatePath: /app/certs/smtp.pfx`.
O certificado é carregado uma única vez quando o listener inicia.

## 🧭 Página de Admin {#admin-page}

Os administradores acessam a página através do botão **SMTP Ingest** na página de contas
(`/SmtpIngest`). Ela
mostra:

- **Status**: se o listener está em execução, os endpoints configurados e
  contadores para entregas aceitas, armazenadas, duplicadas, não mapeadas e falhas, além
  do último horário recebido e o último erro do listener.
- **Mapeamentos de destinatário**: as regras descritas abaixo. Adicione, edite, desative ou exclua
  elas aqui.
- **Entregas recentes**: as últimas 100 transações com remetente do envelope,
  destinatários, resultado, Conta de destino e detalhe do erro.

A página é apenas leitura em relação ao próprio listener; habilitar ou desabilitar
exige uma alteração de configuração e um reinício.

## 🗺️ Mapeamentos de Destinatário {#recipient-mappings}

Uma regra de mapeamento mapeia um destinatário do envelope para uma ou mais contas de Arquivo.
Os padrões não diferenciam maiúsculas de minúsculas e são armazenados normalizados em letras minúsculas.

| Tipo | Padrão | O que faz |
|------|---------|--------------|
| **Deliver to account** | endereço exato (`alice@example.org`) ou `@domain` | Arquiva na conta existente selecionada. Uma regra de `@domain` envia cada endereço daquele domínio para a mesma conta. |
| **Auto-provision account** | apenas `@domain` | Para cada endereço de destinatário, reutiliza a conta com esse endereço de e-mail ou cria uma (`Provider = IMPORT`) e, opcionalmente, concede acesso de usuário a ela. Apenas o destinatário do envelope aciona a criação; veja a etapa de resolução 5 para candidatos de cabeçalho. |
| **Route by headers** | endereço exato | Usa os cabeçalhos da mensagem (`To`, `Cc`, `Bcc`, `Delivered-To`, `X-Original-To`, `X-Envelope-To`, `Envelope-To`, `X-Rcpt-To`) como candidatos, resolve cada candidato novamente e arquiva uma cópia por conta resultante. Uma conta de fallback opcional recebe a mensagem quando nenhum candidato é resolvido. |

Ordem de resolução por destinatário:

1. Uma regra de endereço exato vence sobre uma regra `@domain`.
2. Regras desativadas são ignoradas.
3. O provisionamento automático verifica `lower("EmailAddress")` em todos os provedores primeiro. Uma conta existente (por exemplo, uma conta IMAP do mesmo endereço) é reutilizada, nunca duplicada. A busca e a inserção são serializadas com um lock de consultoria do PostgreSQL, portanto, duas entregas simultâneas para um novo endereço criam uma conta.
4. Múltiplos destinatários de envelope que resolvem para a mesma conta passam por deduplicação; a mensagem é arquivada uma vez nessa conta.
5. O provisionamento automático só cria contas para destinatários do envelope. Um candidato extraído dos cabeçalhos da mensagem por uma regra de **Route by headers** é fornecido pelo remetente, portanto, uma regra de **Auto-provision account** entrega para a conta correspondente quando ela já existe e nunca cria uma para um endereço de cabeçalho.


Contas provisionadas automaticamente não possuem credenciais IMAP, são marcadas como **Import Only** e são ignoradas pelo agendador e por ações de sincronização manuais. O `LastSync` delas permanece no epoch Unix. Se uma regra tiver um **Owner**, o usuário é vinculado à conta via `UserMailAccount`; sem um proprietário, apenas administradores podem ver a nova conta até que ela seja atribuída no gerenciamento de usuários.

## 📬 Mailcow Journaling {#mailcow-journaling}

O Mailcow não possui um push de Arquivo integrado, portanto, o journaling é construído a partir de dois de seus próprios recursos: um **BCC map** copia cada mensagem para um endereço de journal dedicado, e um **transport map** roteia esse endereço para o listener. O domínio de journal não precisa de uma Caixa de correio; ele serve apenas como um alvo de encaminhamento. O passo a passo abaixo corresponde a uma configuração de teste verificada: mailcow em um IP puro sem DNS e sem TLS, domínio de journal `archive.mailcow.local`.

### Target scenario {#target-scenario}

Cada mensagem da instância do mailcow, de entrada e de saída, termina em sua própria Conta de Arquivo dedicada no Mail Archiver, sem lacunas:

- Cada Caixa de correio de um domínio com journal recebe suas próprias regras de BCC (uma de entrada, uma de saída) para `localpart@archive.mailcow.local`.
- A regra de Auto-provision no domínio de journal transforma cada endereço de journal distinto em sua própria Conta de Arquivo (`Provider = IMPORT`), de modo que o Arquivo espelha a lista de Caixas de correio um para um.
- As cópias são cegas e o listener nunca envia e-mail, portanto, nenhuma cópia sofre bounce e nenhum loop de e-mail é iniciado; um archiver inacessível significa uma tentativa de reenvio na fila, não uma perda.
- Uma mensagem que chega a várias contas é armazenada uma vez por conta, e duplicatas por conta são reconhecidas pelo Message-ID.

### Prerequisites {#prerequisites}

- Mailcow em execução.
  `MAILCOW_HOSTNAME` deve ser um FQDN não numérico mesmo quando não existir um registro DNS: o postfix rejeita um `myhostname` numérico e não inicia.
- Mail Archiver com `SmtpIngest__Enabled: "true"`, listener vinculado a `0.0.0.0` e a porta publicada (por exemplo `2525:2525`). O próximo salto deve ser alcançável a partir do container postfix: `127.0.0.1` dentro do container é o próprio container, portanto, use o IP do host.

### 1. Route the journal domain to the listener {#1-route-the-journal-domain-to-the-listener}

Admin UI: System > Configuration > Routing > Transport Maps, uma entrada por instalação do mailcow:

- Destination: `archive.mailcow.local` (um domínio fictício de sua escolha, não usado por nenhuma Caixa de correio)
- Next Hop: `[mail-archiver-host]:2525` (host e porta do listener, host entre colchetes)

### 2. Copy mail to the journal address {#2-copy-mail-to-the-journal-address}

Admin UI: Email > Configuration > Address Rewriting > BCC Maps. Por domínio que você deseja fazer o journal, no máximo uma regra de entrada e uma de saída:

- Local Destination: o domínio no mailcow, ex: `your-domain.com`
- BCC Type: Recipient-dependent (incoming mail)
- BCC Destination: `journal@archive.mailcow.local`
- Active: enabled
- Segunda regra com BCC Type Sender-dependent para e-mail de saída

Existe apenas uma regra de entrada e uma de saída por domínio; ajuste as regras existentes em vez de adicionar uma segunda. As cópias são cegas, os destinatários originais não as veem.

### 3. One archive account per mailbox (optional) {#3-one-archive-account-per-mailbox-optional}

Um único endereço de journal coloca todo o e-mail de journal em uma única conta. Para fazer o journal de cada Caixa de correio em sua própria conta, dê a cada Caixa de correio sua própria regra de BCC com o Local Destination definido como o endereço da Caixa de correio e o BCC Destination definido como `localpart@archive.mailcow.local`. Uma regra com um endereço específico como Local Destination só é aceita quando esse endereço existe como uma Caixa de correio ou alias no mailcow. A regra de domínio do passo 4 permanece em vigor.

### 4. Map the journal domain in the archiver {#4-map-the-journal-domain-in-the-archiver}

Na página SMTP Ingest (linkada a partir da página de contas) crie uma regra para `@archive.mailcow.local` com o tipo **Auto-provision account**. Cada endereço de journal distinto então provisiona sua própria conta (`Provider = IMPORT`).

### 5. Verify {#5-verify}

Envie um e-mail para um endereço do domínio e um a partir dele, então verifique o log de entrega na página SMTP Ingest e na página de contas para as contas provisionadas automaticamente. De dentro da stack do mailcow:

```bash
printf 'From: test1@mailcow.test\nTo: test2@mailcow.test\nSubject: test\n\n' \
  | docker exec -i mailcowdockerized-postfix-mailcow-1 sendmail -t
```

Os contadores na página SMTP Ingest estão na memória e são resetados com um reinício; o próprio log de entrega é armazenado no banco de dados e sobrevive a ele.

### Notes {#notes}

- Se o archiver estiver inacessível, o Postfix mantém a cópia de BCC na fila e tenta novamente; a entrega normal não é bloqueada.
- O listener responde `250` para cópias não mapeadas ou não analisáveis, portanto, uma cópia de journal não pode retornar para o remetente original.
- Para criptografia, use um endpoint STARTTLS com um certificado e defina `smtp_tls_security_level = encrypt` para o próximo salto, ou mantenha a porta atrás de um firewall. Um endpoint TLS implícito precisa de modo wrapper e não é coberto por uma entrada de transporte simples.

## 📦 O que é Armazenado {#what-gets-stored}

- Cada Conta de destino recebe sua própria linha `ArchivedEmail` com o mesmo
  Message-ID, a Pasta padrão configurada e o tratamento normal de duplicatas.
  Uma mensagem que chega a duas Contas é armazenada duas vezes, uma por Conta.
- A detecção de duplicatas é por Conta. Se uma Conta também for submetida a Sincronização via IMAP e
  a cópia do Arquivo já existir, a próxima Sincronização IMAP reconhece o Message-ID
  e pula a mensagem.
- Quando o **Original Message Storage** está habilitado, os bytes exatos de SMTP `DATA` são
  armazenados com a fonte `smtp`, de modo que `X-Raw-Message-Source: smtp` os identifica.
  Anexos participam da Deduplicação de Anexo normal.
- O log de entrega registra uma linha por Conta de destino, além de linhas para mensagens
  não mapeadas e que falharam. Um e-mail armazenado cujo original não pôde ser gravado é registrado
  como **Stored** com um texto de detalhe. Linhas mais antigas que `DeliveryLogRetentionDays` são removidas pela
  manutenção do banco de dados.

## 🔒 Notas de Segurança {#security-notes}

- Vincule o listener ao `127.0.0.1` ou a uma interface interna. O listener não
  expõe uma lista de permissões de IP remoto, portanto, a rede ao redor dele é o controle de acesso.
- Adicione um firewall à frente da aplicação como uma segunda camada: restrinja a
  porta de escuta ao endereço ou rede do MTA com um firewall de host, uma política de
  rede de contêiner ou uma regra de firewall no caminho, para que nenhum outro host possa alcançá-lo.
- Use um certificado (STARTTLS ou TLS implícito) e habilite
  `RequireAuthentication` quando o MTA se conectar através de uma rede não confiável.
  A autenticação só funciona via TLS, veja [Autenticação requer TLS](#authentication-needs-tls).
- O listener apenas aceita e-mails. Ele nunca abre conexões de saída e nunca
  envia notificações, bounces ou relatórios de status de entrega.

### Autenticação requer TLS {#authentication-needs-tls}

`RequireAuthentication` só funciona em um endpoint com um certificado
(`CertificatePath`). A biblioteca SMTP oferece `AUTH` apenas em sessões TLS, nunca em uma
conexão de texto simples. Defina `RequireAuthentication` sem um certificado e nenhum cliente poderá
se autenticar, mas todo `MAIL FROM` ainda será rejeitado com `530 authentication required`.
Um `530` é um erro permanente, portanto, o MTA de origem rejeita a cópia do journal para o remetente.
A aplicação não avisa sobre essa combinação na inicialização.

Para usar autenticação:

- Defina `SmtpIngest__Endpoints__N__CertificatePath` (e `CertificatePassword`) para **cada**
  endpoint. `RequireAuthentication` se aplica a todos os endpoints, incluindo aqueles sem
  um certificado.
- Defina `SmtpIngest__ImplicitTls` para `true` para TLS implícito, ou deixe o MTA usar STARTTLS
  no endpoint.
- Configure o MTA para usar STARTTLS ou TLS implícito para este próximo salto. Uma conexão que
  permanece em texto simples não pode se autenticar e é rejeitada.

## 🛠️ Solução de problemas {#troubleshooting}

- O card de status mostra **Not listening** e o último erro quando a porta já está em uso ou o certificado não pode ser carregado. O listener tenta novamente a cada 30 segundos; corrija a configuração e reinicie ou aguarde a próxima tentativa.
- Uma mensagem com o resultado **Unmapped** chegou ao listener, mas nenhuma regra correspondeu. Adicione um mapeamento ou desabilite `AcceptUnknownRecipients` para rejeitar destinatários desconhecidos no momento do RCPT.
- O MTA reporta `530 authentication required` para cada mensagem, embora suas credenciais estejam corretas: o endpoint não possui certificado, portanto `AUTH` nunca é oferecido. Veja [Authentication needs TLS](#authentication-needs-tls).
- Uma linha **Stored** com o detalhe *Archived, but the original message could not be stored* é um novo e-mail cujo original não pôde ser gravado, por exemplo, porque o disco está cheio. O e-mail em si foi enviado para o Arquivo.
- Uma linha **Failed** contém a mensagem de exceção na coluna de detalhes. Uma falha temporária no banco de dados retorna `451` ao MTA, que mantém a mensagem em sua fila e tenta novamente.

Página: 📤 Offload com Janela de Data

# 📤 Offload com Janela de Data {#date-windowed-offload}

[← Voltar para o Índice de Documentação](index.md)

## 📋 Visão Geral {#overview}

Um offload anexa e-mails arquivados mais recentes que um ponto de corte em outra Caixa de correio e deixa tudo o que é mais antigo no Arquivo. Ele existe para migrações onde a nova Caixa de correio deve conter apenas e-mails recentes, enquanto o histórico completo permanece acessível através do Mail Archiver.

Ele difere de [Copy All Emails to Another Mailbox](MailboxMigration.md) de cinco maneiras:

| | Copy All Emails | Offload |
|---|---|---|
| Filtro de data | nenhum, tudo ou nada | ponto de corte, com um limite superior opcional |
| Repetível | não, anexa tudo novamente | sim, pula o que o destino já possui |
| Exclusões de Pasta | não | sim, configurável |
| Renomeação de Pasta | não | sim, configurável |
| Visualização | não | dry run relata por Pasta sem escrever |

O offload apenas anexa ao destino. Ele nunca deleta do Arquivo e nunca toca na Caixa de correio de origem.

## 🔁 Repetir uma execução é seguro {#repeating-a-run-is-safe}

Antes do primeiro anexo, toda a Caixa de correio de destino é indexada e cada mensagem é verificada em relação a ela. Uma execução repetida, portanto, não anexa nada que já tenha chegado e relata como já presente em vez disso. Isso tem três consequências práticas:

- Uma execução interrompida é recuperada simplesmente executando-a novamente.
- Uma execução finalizada pode ser repetida como uma passagem de verificação. Um resultado correto é nada anexado e tudo já presente.
- Mensagens deletadas no destino voltam na próxima execução, porque não estão mais no índice.

Dois critérios decidem se uma mensagem já está presente, nesta ordem:

1. **Message-ID**, normalizado, junto com o assunto e a data de envio. A data deve coincidir dentro de um dia; se qualquer um dos lados não tiver uma data utilizável, apenas o assunto é comparado. Isso faz quase todo o trabalho. Assim como na sincronização, um remetente que reutiliza um `MessageId` para um assunto inalterado com mais frequência do que uma vez por dia ainda pode ser contado como presente, caso em que o e-mail não é anexado à Caixa de correio de destino.
2. **Uma impressão digital (fingerprint)** sobre remetente, destinatários, assunto e hora de envio dentro de dois segundos. Ela só é usada quando a linha arquivada ou a mensagem de destino não possui um Message-ID utilizável. Tais mensagens não podem ser restauradas com seu Message-ID original de forma alguma, portanto, sem este segundo critério, elas seriam duplicadas em cada execução individual. Dois Message-IDs reais, mas diferentes, nunca são pareados pela impressão digital.

O trabalho relata quantos correspondentes vieram da impressão digital separadamente, porque é o critério que pode falhar silenciosamente.

## ⚙️ Configuração {#configuration}

Uma nova seção `Offload`, com padrões que reproduzem o comportamento anterior:

```json
"Offload": {
  "MaxConcurrentJobs": 1,
  "PrefetchMaxMessages": 500000,
  "ExcludedSourceFolders": [],
  "FolderRenameMap": {},
  "MarkAsSeen": true
}
```

| Chave | Padrão | Propósito |
|---|---|---|
| `MaxConcurrentJobs` | `1` | Quantos trabalhos de Restauração ou offload podem ser executados de uma vez. Um mantém o comportamento estritamente serial que a fila de trabalhos sempre teve. No máximo um trabalho por Caixa de correio de destino é executado, independentemente deste valor. |
| `PrefetchMaxMessages` | `500000` | Limite superior de quantas mensagens são indexadas de uma Caixa de correio de destino. Acima disso, a verificação de duplicatas é restringida a uma única Pasta e registra que o fez. |
| `ExcludedSourceFolders` | vazio | Pastas de origem nunca enviadas via offload. Verificadas antes da renomeação e abrangendo subpastas. |
| `FolderRenameMap` | vazio | Reescreve os segmentos iniciais de um caminho de Pasta de origem. |
| `MarkAsSeen` | `true` | Se o e-mail anexado é marcado como lido. |

Ambas as configurações de Pasta são enviadas vazias de propósito. Reescrever ou descartar Pastas sem ser solicitado surpreenderia qualquer pessoa que já utiliza o caminho de Restauração, portanto, uma execução sem configuração migra tudo, incluindo pastas de spam, e cria um segundo conjunto de pastas especiais ao lado das próprias do destino.

### Exclusões e renomeação de Pasta {#folder-exclusions-and-renaming}

Para uma migração de Exchange para Dovecot, as duas configurações geralmente são assim:

```json
"ExcludedSourceFolders": ["Junk E-Mail", "Deleted Items"],
"FolderRenameMap": {
  "Sent Items": "Sent",
  "Deleted Items": "Trash",
  "Junk E-Mail": "Junk"
}
```

Sem o mapa de renomeação, cada Caixa de correio migrada termina com `Sent` e `Sent Items`, porque o Dovecot pré-cria suas próprias pastas de uso especial.

Quatro coisas sobre como estas são aplicadas valem a pena saber, porque cada uma é uma forma de ser surpreendido:

1. **As exclusões são correspondidas primeiro**, contra o nome de origem. Se a renomeação acontecesse primeiro, uma exclusão em `Deleted Items` nunca seria acionada uma vez que já tivesse se tornado `Trash`.
2. **A renomeação reescreve o prefixo de caminho correspondente mais longo**, em limites de segmento. `Sent Items` tornando-se `Sent` também transforma `Sent Items/2019` em `Sent/2019`, e deixa `Sent Items Archive` como está.
3. **A correspondência não diferencia maiúsculas de minúsculas**, e tanto `/` quanto `\` contam como separadores.
4. **Duas pastas de origem podem colapsar em um único destino.** `Sent Items` e `Sent` tornando-se `Sent` está tudo bem e não abre a Pasta de destino duas vezes.

Alterar o mapa de renomeação entre duas execuções não duplica nada, porque a verificação de duplicatas cobre toda a Caixa de correio de destino em vez de uma única Pasta resolvida.

## 🖥️ Executando pela interface {#running-it-from-the-interface}

Na página de detalhes de uma Conta, **Offload to Another Mailbox** abre um formulário com a Caixa de correio de destino, a Pasta raiz de destino, se deve preservar a estrutura de Pastas, a janela de data, um interruptor de dry run e se deve marcar o e-mail anexado como lido. As exclusões e o mapa de renomeação configurados são exibidos apenas para leitura, para que uma execução nunca seja uma surpresa.

O trabalho é colocado na fila e seu progresso e relatório por Pasta aparecem na página de status do trabalho e sob **Jobs**. O relatório por Pasta nomeia as pastas de origem, portanto, é mostrado apenas ao usuário que iniciou o trabalho e aos administradores.

A Caixa de correio de destino pode ser uma Conta IMAP desativada, por exemplo, para provisionar um destino de migração antes de entrar em produção; a execução falha de forma clara na conexão se o destino for inacessível. Contas do Microsoft 365 não podem ser destinos de offload; o caminho de Restauração do Graph permanece inalterado.

### Quem pode executar {#who-may-run-it}

Administradores podem fazer offload entre quaisquer duas Contas. Um self-manager pode fazer offload **apenas entre as Contas atribuídas a ele**, em ambas as extremidades: a de origem, porque a página da Conta já é delimitada dessa forma, e a de destino, porque a lista de destino é restringida ao mesmo conjunto e a solicitação é verificada contra ele novamente quando o trabalho é iniciado. Um self-manager com uma única Conta atribuída, portanto, não tem um destino elegível e é informado disso.

O escopo vem de `IAccountAccessResolver`, o mesmo resolvedor que a REST API e o servidor MCP usam, portanto, há uma definição de quem pode usar qual Caixa de correio. A decisão em si reside em `OffloadTargetEligibility`, que tanto a lista de destino quanto a verificação de solicitação chamam, portanto, o que o formulário oferece e o que o servidor aceita não podem divergir.

## ⌨️ Executando pela linha de comando {#running-it-from-the-command-line}

```bash
docker compose exec mailarchive-app dotnet MailArchiver.dll \
  --offload --source-account-id 3 --target-account-id 7 \
  --since 2025-08-01 \
  [--until 2026-08-01] [--target-folder INBOX] \
  [--preserve-folders] [--dry-run] [--no-mark-seen]
```

| Argumento | Significado |
|---|---|
| `--source-account-id` | Conta de onde ler o e-mail arquivado. Obrigatório. |
| `--target-account-id` | Conta IMAP para anexar. Obrigatório, e deve ser diferente da origem. |
| `--since` | Limite inferior inclusivo na data de envio, `YYYY-MM-DD`. Obrigatório. |
| `--until` | Limite superior inclusivo opcional. |
| `--target-folder` | Pasta raiz na Caixa de correio de destino. Padrão é `INBOX`. |
| `--preserve-folders` | Recriar a estrutura de Pasta de origem abaixo da raiz. |
| `--dry-run` | Relatar o que aconteceria, sem anexar nada. |
| `--no-mark-seen` | Anexar sem a flag Seen. |

Códigos de saída:

| Código | Significado |
|---|---|
| `0` | Tudo foi anexado ou já estava presente. |
| `1` | Pelo menos uma mensagem falhou, ou a própria execução falhou. |
| `2` | A invocação estava errada: argumentos incorretos ou ausentes, conta desconhecida, destino não é IMAP, origem igual ao destino. |

Uma invocação lida com uma Caixa de correio, o que torna uma frota de caixas de correio programável a partir de um CSV de origem, destino e ponto de corte.

> **Executando vários de uma vez.** A regra de um trabalho por destino só existe dentro de um único processo, portanto, duas invocações de linha de comando simultâneas contra a *mesma* Caixa de correio de destino poderiam cada uma pegar seu índice de duplicatas antes que a outra comece a escrever, e poderiam então ambas anexar o mesmo e-mail. Particione o trabalho para que cada invocação simultânea tenha um destino diferente, o que é o caso normal quando cada linha de um CSV é uma Caixa de correio diferente.

## 🗓️ Como o ponto de corte é interpretado {#how-the-cutoff-is-interpreted}

- O filtro é sobre **a data de envio**, não sobre quando uma mensagem foi arquivada. O timestamp de arquivado é o momento da execução do arquivamento e não tem significado para um ponto de corte.
- Uma janela relativa como "os últimos doze meses" é **resolvida para uma data fixa quando o trabalho é criado**. Um trabalho pode rodar por muito tempo e ser repetido depois, e ele tem que selecionar o mesmo e-mail todas as vezes; uma janela relativa armazenada sofreria derivação.
- Os pontos de corte são interpretados no **fuso horário de exibição configurado**, o mesmo que a tela de busca mostra, e o limite inferior é inclusivo a partir de 00:00 daquele dia. Um limite superior inclui o dia inteiro. Janelas relativas ("os últimos N meses") também são resolvidas nesse fuso horário de exibição, correspondendo a como `SentDate` é armazenado.

### Limitação conhecida {#known-limitation}

- Quando o índice de duplicatas atinge `Offload:PrefetchMaxMessages`, o escopo é reduzido e registrado em vez de ser tentado novamente contra uma única Pasta. O fallback `restrictToFolder` que o construtor de índice oferece não é usado atualmente pelo caminho de offload; aumentar o limite é o remédio suportado.

## 📋 Uma migração, de ponta a ponta {#a-migration-end-to-end}

1. Crie as Caixas de correio de destino. Para muitas de uma vez, veja a importação em massa de CSV em [Account Import](Account-Import.md).
2. Configure `Offload:ExcludedSourceFolders` e `Offload:FolderRenameMap`. Ambos são vazios por padrão, portanto, pular isso migra pastas de spam e cria pastas especiais duplicadas.
3. Confirme que cada Caixa de correio de origem está totalmente arquivada antes de fazer o offload dela.
4. **Faça um dry run de tudo.** Verifique as contagens e os nomes de Pasta de destino resolvidos antes que qualquer coisa seja escrita.
5. Execução real. Comece com `MaxConcurrentJobs` em 2 e aumente apenas após observar como o servidor de destino lida com isso; o Dovecot limita conexões simultâneas por usuário e por IP.
6. Repita a execução para verificar. Espere que nada seja anexado e tudo já esteja presente.
7. Desative as Contas de origem.

O rendimento é limitado por `BatchOperation:PauseBetweenEmailsMs`, que é 50 ms por padrão e, portanto, permite no máximo vinte anexos por segundo antes que a latência do servidor seja contabilizada.

## 🔍 O que os contadores significam {#what-the-counters-mean}

| Contador | Significado |
|---|---|
| Anexado (Appended) | Escrito no destino. Em um dry run, o que teria sido escrito. |
| Já presente (Already present) | O destino já o possuía, por qualquer um dos critérios. |
| de total por impressão digital | Quantos foram reconhecidos pelo segundo critério em vez de pelo Message-ID. |
| Pasta excluída (Excluded folder) | Pulada porque a Pasta de origem está excluída. |
| Falhou (Failed) | Não pôde ser anexado. |

Um aviso é relatado se o índice de duplicatas não cobriu toda a Caixa de correio de destino, o que acontece acima de `PrefetchMaxMessages` ou quando uma Pasta não pôde ser lida. Nesse estado, uma execução repetida pode anexar e-mails que já estão presentes nas partes que não foram indexadas.

## ⚠️ Notas e limites {#notes-and-limits}

- O e-mail restaurado agora carrega seu **tempo de entrega original** como a data interna do IMAP, extraída da cadeia `Received` da mensagem e recorrendo à data de envio. Anteriormente, ele carregava o tempo da execução do arquivamento, o que quebrava a ordenação no lado do servidor por chegada e qualquer regra baseada em idade no destino.
- Como uma execução repetida pula o que já está presente, uma data interna errada não pode ser corrigida reexecutando: as mensagens são reconhecidas e puladas. Acerte isso antes de uma execução de produção, ou delete as mensagens afetadas no destino e execute novamente.
- O Microsoft 365 não é suportado como destino de offload.
- A detecção de duplicatas só pode reconhecer o que ela pode ver na Caixa de correio de destino. E-mails que chegaram ao destino por algum outro caminho são capturados apenas na medida em que os dois critérios por acaso coincidam com eles.

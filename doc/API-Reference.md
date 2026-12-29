# API Reference

!!! warning "Generated page — do not edit"

    This page is rendered from the OpenAPI specification at
    `doc/assets/openapi-v1.json`. Edit the specification or the
    generator (`tools/gen_api_reference.py`), not this file.
    CI fails if the two drift apart.

Specification: `MailArchiver | v1`, version `1.0.0`

For authentication, pagination, error handling and rate limiting see
[the API guide](API.md). This page is the endpoint and data-type reference.

## Endpoints

| Method | Path |
| ------ | ---- |
| `GET` | [`/api/v1/accounts`](#apiv1accounts) |
| `GET` | [`/api/v1/accounts/{id}/folders`](#apiv1accountsidfolders) |
| `GET` | [`/api/v1/emails`](#apiv1emails) |
| `GET` | [`/api/v1/emails/{id}`](#apiv1emailsid) |
| `GET` | [`/api/v1/emails/{id}/attachments/{attachmentId}`](#apiv1emailsidattachmentsattachmentid) |
| `GET` | [`/api/v1/emails/{id}/attachments/{attachmentId}/invoice-pdf`](#apiv1emailsidattachmentsattachmentidinvoice-pdf) |
| `GET` | [`/api/v1/emails/{id}/eml`](#apiv1emailsideml) |
| `GET` | [`/api/v1/emails/{id}/raw`](#apiv1emailsidraw) |
| `GET` | [`/api/v1/health`](#apiv1health) |
| `GET` | [`/api/v1/health/live`](#apiv1healthlive) |
| `GET` | [`/api/v1/health/ready`](#apiv1healthready) |
| `GET` | [`/api/v1/logs`](#apiv1logs) |
| `GET` | [`/api/v1/stats`](#apiv1stats) |

### `GET` /api/v1/accounts { #apiv1accounts }

| Status | Content type | Schema |
| ------ | ------------ | ------ |
| 200 | `application/json` | [MailAccountDto](#mailaccountdto)[] |

### `GET` /api/v1/accounts/{id}/folders { #apiv1accountsidfolders }

| Name | In | Type | Required | Default |
| ---- | -- | ---- | -------- | ------- |
| `id` | path | integer (int32) | yes | — |

| Status | Content type | Schema |
| ------ | ------------ | ------ |
| 200 | `application/json` | [FolderNodeDto](#foldernodedto)[] |

### `GET` /api/v1/emails { #apiv1emails }

| Name | In | Type | Required | Default |
| ---- | -- | ---- | -------- | ------- |
| `q` | query | string | no | — |
| `from` | query | string (date-time) | no | — |
| `to` | query | string (date-time) | no | — |
| `accountId` | query | integer (int32) | no | — |
| `folder` | query | string | no | — |
| `direction` | query | string | no | — |
| `page` | query | integer (int32) | no | 1 |
| `pageSize` | query | integer (int32) | no | 0 |
| `sortBy` | query | string | no | — |
| `sortOrder` | query | string | no | — |

| Status | Content type | Schema |
| ------ | ------------ | ------ |
| 200 | `application/json` | [PagedResultDtoOfEmailSummaryDto](#pagedresultdtoofemailsummarydto) |

### `GET` /api/v1/emails/{id} { #apiv1emailsid }

| Name | In | Type | Required | Default |
| ---- | -- | ---- | -------- | ------- |
| `id` | path | integer (int32) | yes | — |

| Status | Content type | Schema |
| ------ | ------------ | ------ |
| 200 | `application/json` | [EmailDetailDto](#emaildetaildto) |

### `GET` /api/v1/emails/{id}/attachments/{attachmentId} { #apiv1emailsidattachmentsattachmentid }

| Name | In | Type | Required | Default |
| ---- | -- | ---- | -------- | ------- |
| `id` | path | integer (int32) | yes | — |
| `attachmentId` | path | integer (int32) | yes | — |

| Status | Content type | Schema |
| ------ | ------------ | ------ |
| 200 | — | no body |

### `GET` /api/v1/emails/{id}/attachments/{attachmentId}/invoice-pdf { #apiv1emailsidattachmentsattachmentidinvoice-pdf }

| Name | In | Type | Required | Default |
| ---- | -- | ---- | -------- | ------- |
| `id` | path | integer (int32) | yes | — |
| `attachmentId` | path | integer (int32) | yes | — |

| Status | Content type | Schema |
| ------ | ------------ | ------ |
| 200 | `application/pdf` | [FileContentResult](#filecontentresult) |
| 403 | `application/problem+json` | [ProblemDetails](#problemdetails) |
| 404 | `application/problem+json` | [ProblemDetails](#problemdetails) |

### `GET` /api/v1/emails/{id}/eml { #apiv1emailsideml }

| Name | In | Type | Required | Default |
| ---- | -- | ---- | -------- | ------- |
| `id` | path | integer (int32) | yes | — |

| Status | Content type | Schema |
| ------ | ------------ | ------ |
| 200 | `message/rfc822` | any |

### `GET` /api/v1/emails/{id}/raw { #apiv1emailsidraw }

| Name | In | Type | Required | Default |
| ---- | -- | ---- | -------- | ------- |
| `id` | path | integer (int32) | yes | — |

| Status | Content type | Schema |
| ------ | ------------ | ------ |
| 200 | `message/rfc822` | any |

### `GET` /api/v1/health { #apiv1health }

| Status | Content type | Schema |
| ------ | ------------ | ------ |
| 200 | `application/json` | any |
| 503 | `application/json` | any |

### `GET` /api/v1/health/live { #apiv1healthlive }

| Status | Content type | Schema |
| ------ | ------------ | ------ |
| 200 | `application/json` | any |

### `GET` /api/v1/health/ready { #apiv1healthready }

| Status | Content type | Schema |
| ------ | ------------ | ------ |
| 200 | `application/json` | any |
| 503 | `application/json` | any |

### `GET` /api/v1/logs { #apiv1logs }

| Name | In | Type | Required | Default |
| ---- | -- | ---- | -------- | ------- |
| `from` | query | string (date-time) | no | — |
| `to` | query | string (date-time) | no | — |
| `username` | query | string | no | — |
| `type` | query | string | no | — |
| `page` | query | integer (int32) | no | 1 |
| `pageSize` | query | integer (int32) | no | 0 |

| Status | Content type | Schema |
| ------ | ------------ | ------ |
| 200 | `application/json` | [PagedResultDtoOfAccessLogDto](#pagedresultdtoofaccesslogdto) |
| 400 | `application/problem+json` | [ProblemDetails](#problemdetails) |
| 400 | `application/json` | any |
| 403 | `application/problem+json` | [ProblemDetails](#problemdetails) |
| 403 | `application/json` | any |

### `GET` /api/v1/stats { #apiv1stats }

| Status | Content type | Schema |
| ------ | ------------ | ------ |
| 200 | `application/json` | [StatsDto](#statsdto) |

## Data types

### AccessLogDto { #accesslogdto }

| Property | Type | Required |
| -------- | ---- | -------- |
| `deletionReason` | null | no |
| `emailFrom` | null | no |
| `emailId` | null (int32) | no |
| `emailSubject` | null | no |
| `id` | integer (int32) | no |
| `mailAccountId` | null (int32) | no |
| `mailAccountName` | null | no |
| `searchParameters` | null | no |
| `timestamp` | string (date-time) | no |
| `type` | string | no |
| `username` | string | no |

### AttachmentDto { #attachmentdto }

| Property | Type | Required |
| -------- | ---- | -------- |
| `contentType` | string | no |
| `fileName` | string | no |
| `id` | integer (int32) | no |
| `size` | integer (int64) | no |

### EmailDetailDto { #emaildetaildto }

| Property | Type | Required |
| -------- | ---- | -------- |
| `accountId` | integer (int32) | no |
| `attachments` | [AttachmentDto](#attachmentdto)[] | no |
| `bcc` | string | no |
| `cc` | string | no |
| `folderName` | string | no |
| `from` | string | no |
| `hasAttachments` | boolean | no |
| `hasRawMessage` | boolean | no |
| `htmlBody` | null | no |
| `id` | integer (int32) | no |
| `isOutgoing` | boolean | no |
| `messageId` | string | no |
| `receivedDate` | string (date-time) | no |
| `sentDate` | string (date-time) | no |
| `subject` | string | no |
| `textBody` | null | no |
| `to` | string | no |

### EmailSummaryDto { #emailsummarydto }

| Property | Type | Required |
| -------- | ---- | -------- |
| `accountId` | integer (int32) | no |
| `folderName` | string | no |
| `from` | string | no |
| `hasAttachments` | boolean | no |
| `id` | integer (int32) | no |
| `isOutgoing` | boolean | no |
| `sentDate` | string (date-time) | no |
| `subject` | string | no |
| `to` | string | no |

### EntityTagHeaderValue { #entitytagheadervalue }

| Property | Type | Required |
| -------- | ---- | -------- |
| `isWeak` | boolean | no |
| `tag` | [StringSegment](#stringsegment) | no |

### FileContentResult { #filecontentresult }

| Property | Type | Required |
| -------- | ---- | -------- |
| `contentType` | null | no |
| `enableRangeProcessing` | boolean | no |
| `entityTag` | any | no |
| `fileContents` | string (byte) | no |
| `fileDownloadName` | null | no |
| `lastModified` | null (date-time) | no |

### FolderNodeDto { #foldernodedto }

| Property | Type | Required |
| -------- | ---- | -------- |
| `children` | [FolderNodeDto](#foldernodedto)[] | no |
| `fullPath` | string | no |
| `level` | integer (int32) | no |
| `name` | string | no |
| `totalCount` | integer (int32) | no |

### MailAccountDto { #mailaccountdto }

| Property | Type | Required |
| -------- | ---- | -------- |
| `emailAddress` | string | no |
| `id` | integer (int32) | no |
| `isEnabled` | boolean | no |
| `lastSync` | string (date-time) | no |
| `name` | string | no |
| `provider` | string | no |

### PagedResultDtoOfAccessLogDto { #pagedresultdtoofaccesslogdto }

| Property | Type | Required |
| -------- | ---- | -------- |
| `items` | [AccessLogDto](#accesslogdto)[] | no |
| `page` | integer (int32) | no |
| `pageSize` | integer (int32) | no |
| `totalItems` | integer (int32) | no |
| `totalPages` | integer (int32) | no |

### PagedResultDtoOfEmailSummaryDto { #pagedresultdtoofemailsummarydto }

| Property | Type | Required |
| -------- | ---- | -------- |
| `items` | [EmailSummaryDto](#emailsummarydto)[] | no |
| `page` | integer (int32) | no |
| `pageSize` | integer (int32) | no |
| `totalItems` | integer (int32) | no |
| `totalPages` | integer (int32) | no |

### ProblemDetails { #problemdetails }

| Property | Type | Required |
| -------- | ---- | -------- |
| `detail` | null | no |
| `instance` | null | no |
| `status` | null (int32) | no |
| `title` | null | no |
| `type` | null | no |

### StatsDto { #statsdto }

| Property | Type | Required |
| -------- | ---- | -------- |
| `accounts` | integer (int32) | no |
| `attachments` | integer (int32) | no |
| `databaseSizeInMB` | string | no |
| `emails` | integer (int32) | no |

### StringSegment { #stringsegment }

| Property | Type | Required |
| -------- | ---- | -------- |
| `buffer` | null | no |
| `hasValue` | boolean | no |
| `length` | integer (int32) | no |
| `offset` | integer (int32) | no |
| `value` | null | no |

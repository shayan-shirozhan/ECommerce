# Product image uploads

Product images can still be registered by URL through `POST /api/product-images`. For files uploaded by an administrator, use `POST /api/product-images/upload` with `multipart/form-data`.

## Upload contract

The upload endpoint is protected by the existing Admin role policy and the shared write rate limiter. The form fields are:

| Field | Required | Description |
|---|---|---|
| `ProductId` | Yes | Product that owns the image |
| `ProductVariantId` | No | Variant that owns the image; it must belong to `ProductId` |
| `File` | Yes | Image file, maximum 5 MiB |
| `AltText` | No | Alternative text, maximum 250 characters |
| `SortOrder` | No | Non-negative display order; defaults to `0` |
| `IsPrimary` | No | Whether this is the primary image; defaults to `false` |

Only JPEG, PNG, and WebP signatures are accepted. The server detects the file format from the bytes; it does not trust the submitted filename or MIME type. The stored filename is a random GUID and the matching extension is selected by the server. Files larger than 5 MiB are rejected; request bodies also have a small multipart-overhead allowance.

Example using PowerShell and `curl.exe`:

```powershell
curl.exe --request POST "http://localhost:8080/api/product-images/upload" `
  --header "Authorization: Bearer $env:ADMIN_ACCESS_TOKEN" `
  --form "ProductId=<PRODUCT_GUID>" `
  --form "AltText=Front view" `
  --form "SortOrder=0" `
  --form "IsPrimary=true" `
  --form "File=@.\product-front.png;type=image/png"
```

A successful upload returns `201 Created` with the new product-image ID. The existing `GET /api/product-images/{id}` response contains a relative URL such as `/uploads/product-images/<random-guid>.png`; request that URL from the same API host to retrieve the image.

Invalid metadata, unsupported signatures, and file-size violations return `400 Bad Request`. A request body above the configured ASP.NET Core request limit is rejected with `413 Payload Too Large`. Product and variant ownership errors retain the existing `404` / `409` behavior.

## Storage implementation

`IFileStorage` is an Application abstraction. The current Infrastructure implementation, `LocalFileStorage`, writes the file to disk and returns a host-relative URL. No database migration is required: the existing `ProductImage.Url` field stores that URL.

Configuration in `ECommerce.API/appsettings.json`:

```json
{
  "FileStorage": {
    "RootPath": "App_Data/product-images",
    "RequestPath": "/uploads/product-images"
  }
}
```

`RootPath` may be relative to the API content root or an absolute path. `RequestPath` is the public URL prefix served by ASP.NET Core Static File Middleware. Only `.jpg`, `.png`, and `.webp` are exposed, with the corresponding image content types. GUID file names are served with long-lived immutable cache headers.

The Development and public Demo Docker Compose profiles mount separate named volumes at `/app/App_Data/product-images`. The container image creates the directory and grants write access to the non-root API user. Back up the image volume alongside the database if product uploads must survive a host or volume replacement. A database backup alone does not contain uploaded file bytes.

## Deletion and consistency

Deleting a product-image record commits the database change first and then asks `IFileStorage` to remove a file managed by the local provider. External URLs are ignored. A filesystem cleanup failure is logged after the database deletion; it does not turn a committed delete into a failed HTTP response. Uploads use a compensating cleanup if persisting the database record fails. The database and filesystem are not a distributed transaction, so a process crash between the two operations can still leave an orphaned file.

The local implementation checks file signatures and enforces a hard streaming size limit. It does not decode and re-encode image pixels. For a public production service accepting untrusted uploads at scale, add image decoding/re-encoding, malware scanning as required by the threat model, and preferably an object-storage implementation behind `IFileStorage`. A local volume is suitable for a single API instance; multiple replicas need shared durable storage or an object-storage adapter so every replica can serve the same URLs.

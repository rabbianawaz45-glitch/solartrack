# Ready-made parts for the field screens

Add the component class to your screen's `imports`, then use it in the template.

| Part | Template | Gives you |
|---|---|---|
| `PhotoPicker` | `<app-photo-picker (photosChange)="photos = $event" />` | Resized `File[]` |
| `SignatureBox` | `<app-signature-box (signatureChange)="signature = $event" />` | PNG `Blob` or `null` |
| `SyncStatus` | `<app-sync-status />` | Waiting and rejected items |

Send every action through `AutoSync` (already started in `app.config.ts`), not directly through `HttpClient`. It adds `clientRequestId`. Check the other body fields in Swagger.

```ts
await this.sync.submit({ jobId, path: `jobs/${jobId}/start`, body: { latitude, longitude, accuracyM } });
await this.sync.submit({ jobId, path: `jobs/${jobId}/fail`, body: { reason } });

// Report first, then complete (or fail).
await this.sync.submit({
  jobId, path: `jobs/${jobId}/report`, multipart: true,
  body: { Outcome: 'completed', Notes: notes, Checklist: JSON.stringify(answers), SubmittedAt: new Date().toISOString() },
  files: [
    ...photos.map((photo) => ({ field: 'Photos', blob: photo, name: photo.name })),
    { field: 'Signature', blob: signature, name: 'signature.png' }
  ]
});
await this.sync.submit({ jobId, path: `jobs/${jobId}/complete`, body: {} });

await this.sync.submit({ jobId: null, path: 'duty/end', body: {} });
```

`answers` is a list of `{ checklistItemId, isChecked }`. For a failure report use `Outcome: 'failed'` and leave the signature out if there is none.

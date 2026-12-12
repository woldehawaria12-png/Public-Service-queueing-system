import { randomUUID } from 'crypto';
import { extname, join } from 'path';
import { mkdirSync } from 'fs';
import { diskStorage, StorageEngine } from 'multer';
import { PutObjectCommand, S3Client } from '@aws-sdk/client-s3';

export const UPLOADS_DIR = join(process.cwd(), 'uploads');

export function ensureUploadsDir() {
  mkdirSync(UPLOADS_DIR, { recursive: true });
}

// S3-compatible storage (AWS S3, Cloudflare R2, MinIO, etc.).
// Enabled when S3_BUCKET + S3_ACCESS_KEY_ID + S3_SECRET_ACCESS_KEY are set.
// S3_ENDPOINT is required for non-AWS providers (e.g. https://<account>.r2.cloudflarestorage.com).
// S3_PUBLIC_URL optionally overrides the public base URL used in stored file URLs
// (e.g. a custom domain or bucket URL); defaults to <endpoint>/<bucket> or the AWS virtual-hosted URL.

const S3_BUCKET = process.env.S3_BUCKET;
const S3_KEY = process.env.S3_ACCESS_KEY_ID;
const S3_SECRET = process.env.S3_SECRET_ACCESS_KEY;
const S3_ENDPOINT = process.env.S3_ENDPOINT;
const S3_REGION = process.env.S3_REGION || 'auto';
const S3_PUBLIC_URL = process.env.S3_PUBLIC_URL?.replace(/\/$/, '');

export function isS3Configured() {
  return Boolean(S3_BUCKET && S3_KEY && S3_SECRET);
}

let s3: S3Client | null = null;
function getS3() {
  if (!s3) {
    s3 = new S3Client({
      region: S3_REGION,
      endpoint: S3_ENDPOINT || undefined,
      forcePathStyle: Boolean(S3_ENDPOINT),
      credentials: { accessKeyId: S3_KEY!, secretAccessKey: S3_SECRET! }
    });
  }
  return s3;
}

function makeFilename(originalname: string) {
  return `${randomUUID()}${extname(originalname).toLowerCase()}`;
}

// Multer storage engine that streams uploads to S3 when configured, else local disk.
export const uploadStorage: StorageEngine = isS3Configured()
  ? {
      _handleFile(req, file, cb) {
        const filename = makeFilename(file.originalname);
        const chunks: Buffer[] = [];
        file.stream.on('data', (c: Buffer) => chunks.push(c));
        file.stream.on('end', async () => {
          try {
            await getS3().send(new PutObjectCommand({
              Bucket: S3_BUCKET,
              Key: filename,
              Body: Buffer.concat(chunks),
              ContentType: file.mimetype
            }));
            cb(null, { filename, path: filename, size: Buffer.concat(chunks).length } as Express.Multer.File);
          } catch (err) {
            cb(err as Error, undefined as never);
          }
        });
        file.stream.on('error', (err) => cb(err, undefined as never));
      },
      _removeFile(_req, file, cb) {
        // Objects are immutable here; nothing to remove locally.
        cb(null);
      }
    }
  : diskStorage({
      destination: (_req, _file, cb) => {
        ensureUploadsDir();
        cb(null, UPLOADS_DIR);
      },
      filename: (_req, file, cb) => cb(null, makeFilename(file.originalname))
    });

// Public URL stored in the DB / returned to clients.
export function publicFileUrl(filename: string) {
  if (isS3Configured()) {
    if (S3_PUBLIC_URL) return `${S3_PUBLIC_URL}/${filename}`;
    if (S3_ENDPOINT) return `${S3_ENDPOINT.replace(/\/$/, '')}/${S3_BUCKET}/${filename}`;
    return `https://${S3_BUCKET}.s3.${S3_REGION}.amazonaws.com/${filename}`;
  }
  return `/uploads/${filename}`;
}

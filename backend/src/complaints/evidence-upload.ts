import { BadRequestException } from '@nestjs/common';
import { diskStorage } from 'multer';
import { extname } from 'path';
import { randomUUID } from 'crypto';
import { UPLOADS_DIR, ensureUploadsDir } from '../auth/photo-upload';

const EVIDENCE_MIME = /^image\/(jpeg|jpg|png|webp|gif)$|^application\/pdf$/;

export const evidenceStorage = diskStorage({
  destination: (_req, _file, cb) => {
    ensureUploadsDir();
    cb(null, UPLOADS_DIR);
  },
  filename: (_req, file, cb) => {
    cb(null, `${randomUUID()}${extname(file.originalname).toLowerCase()}`);
  }
});

type UploadedFile = { mimetype: string; originalname: string };

export function evidenceFileFilter(_req: unknown, file: UploadedFile, cb: (error: Error | null, acceptFile: boolean) => void) {
  if (!EVIDENCE_MIME.test(file.mimetype)) {
    return cb(new BadRequestException('Only JPEG, PNG, WEBP, GIF images or PDF files are allowed.'), false);
  }
  cb(null, true);
}

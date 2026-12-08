import { BadRequestException } from '@nestjs/common';
import { diskStorage } from 'multer';
import { extname, join } from 'path';
import { randomUUID } from 'crypto';
import { mkdirSync } from 'fs';

export const UPLOADS_DIR = join(process.cwd(), 'uploads');

const IMAGE_MIME = /^image\/(jpeg|jpg|png|webp|gif)$/;

export function ensureUploadsDir() {
  mkdirSync(UPLOADS_DIR, { recursive: true });
}

export const photoStorage = diskStorage({
  destination: (_req, _file, cb) => {
    ensureUploadsDir();
    cb(null, UPLOADS_DIR);
  },
  filename: (_req, file, cb) => {
    cb(null, `${randomUUID()}${extname(file.originalname).toLowerCase()}`);
  }
});

type UploadedFile = { mimetype: string; originalname: string };

export function imageFileFilter(_req: unknown, file: UploadedFile, cb: (error: Error | null, acceptFile: boolean) => void) {
  if (!IMAGE_MIME.test(file.mimetype)) {
    return cb(new BadRequestException('Only JPEG, PNG, WEBP or GIF images are allowed.'), false);
  }
  cb(null, true);
}

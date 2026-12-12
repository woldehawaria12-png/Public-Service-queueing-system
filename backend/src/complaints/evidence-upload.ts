import { BadRequestException } from '@nestjs/common';
import { uploadStorage } from '../storage/upload-storage';

const EVIDENCE_MIME = /^image\/(jpeg|jpg|png|webp|gif)$|^application\/pdf$/;

export const evidenceStorage = uploadStorage;

type UploadedFile = { mimetype: string; originalname: string };

export function evidenceFileFilter(_req: unknown, file: UploadedFile, cb: (error: Error | null, acceptFile: boolean) => void) {
  if (!EVIDENCE_MIME.test(file.mimetype)) {
    return cb(new BadRequestException('Only JPEG, PNG, WEBP, GIF images or PDF files are allowed.'), false);
  }
  cb(null, true);
}

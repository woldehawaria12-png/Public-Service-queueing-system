import { BadRequestException } from '@nestjs/common';
import { uploadStorage } from '../storage/upload-storage';

export { UPLOADS_DIR, ensureUploadsDir } from '../storage/upload-storage';

const IMAGE_MIME = /^image\/(jpeg|jpg|png|webp|gif)$/;

export const photoStorage = uploadStorage;

type UploadedFile = { mimetype: string; originalname: string };

export function imageFileFilter(_req: unknown, file: UploadedFile, cb: (error: Error | null, acceptFile: boolean) => void) {
  if (!IMAGE_MIME.test(file.mimetype)) {
    return cb(new BadRequestException('Only JPEG, PNG, WEBP or GIF images are allowed.'), false);
  }
  cb(null, true);
}

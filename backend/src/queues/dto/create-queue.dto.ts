import { IsUUID } from 'class-validator';
export class CreateQueueDto {
  @IsUUID() busId!: string;
  // Temporary development identity. Replace with req.user.id from a JWT guard before production.
  @IsUUID() passengerId!: string;
}

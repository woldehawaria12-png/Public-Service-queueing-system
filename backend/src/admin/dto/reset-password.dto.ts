import { IsNotEmpty, IsString, IsUUID, MaxLength, MinLength } from 'class-validator';

export class ResetPasswordDto {
  @IsUUID()
  userId: string;

  @IsString()
  @MinLength(8)
  @MaxLength(72)
  newPassword: string;
}

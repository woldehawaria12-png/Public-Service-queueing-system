import { IsIn, IsNotEmpty, IsOptional, IsString, Matches, MaxLength, MinLength } from 'class-validator';

const STAFF_ROLES = ['SUPERVISOR', 'DRIVER', 'COMPLAINTS_OFFICER', 'COMPLAINTS_MANAGER', 'ORG_HEAD'];

export class CreateSupervisorDto {
  @IsString()
  @IsNotEmpty()
  @MaxLength(120)
  fullName: string;

  @IsString()
  @IsNotEmpty()
  @Matches(/^[0-9+\-\s()]{7,20}$/, { message: 'Phone must be 7-20 digits and may include +, -, spaces or parentheses.' })
  phone: string;

  @IsString()
  @MinLength(8)
  @MaxLength(72)
  password: string;

  @IsOptional()
  @IsString()
  @MaxLength(120)
  organization?: string;

  @IsOptional()
  @IsIn(STAFF_ROLES)
  role?: string;
}

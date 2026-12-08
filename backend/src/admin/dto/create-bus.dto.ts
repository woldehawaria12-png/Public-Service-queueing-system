import { BusType } from '@prisma/client';
import { IsEnum, IsInt, IsNotEmpty, IsOptional, IsString, Matches, Max, MaxLength, Min } from 'class-validator';

export class CreateBusDto {
  @IsString()
  @IsNotEmpty()
  @MaxLength(120)
  name: string;

  @IsString()
  @IsNotEmpty()
  @Matches(/^\d{4}$/, { message: 'Side number must be exactly 4 digits.' })
  sideNumber: string;

  @IsString()
  @IsNotEmpty()
  @MaxLength(20)
  plateNumber: string;

  @IsOptional()
  @IsEnum(BusType)
  busType?: BusType;

  @IsString()
  @IsNotEmpty()
  @MaxLength(200)
  route: string;

  @IsOptional()
  @IsInt()
  @Min(1)
  @Max(200)
  capacity?: number;

  @IsOptional()
  @IsString()
  @MaxLength(120)
  driverFullName?: string;

  @IsOptional()
  @IsString()
  @Matches(/^[0-9+\-\s()]{7,20}$/, { message: 'Driver phone must be 7-20 digits.' })
  driverPhone?: string;
}

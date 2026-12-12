import { ArrayMaxSize, IsArray, IsDateString, IsIn, IsInt, IsNotEmpty, IsOptional, IsString, IsUUID, Max, MaxLength, Min, MinLength } from 'class-validator';

export const COMPLAINT_STATUSES = [
  'SUBMITTED', 'UNDER_REVIEW', 'ACCEPTED', 'REJECTED', 'ASSIGNED', 'UNDER_INVESTIGATION',
  'AWAITING_DRIVER_RESPONSE', 'AWAITING_PASSENGER_INFORMATION', 'INVESTIGATION_COMPLETED',
  'RETURNED_FOR_REVISION', 'ESCALATED', 'RESOLVED', 'CLOSED', 'REOPENED'
] as const;

export const SEVERITIES = ['CRITICAL', 'HIGH', 'MEDIUM', 'LOW'] as const;
export const PRIORITIES = ['URGENT', 'HIGH', 'NORMAL', 'LOW'] as const;

export class CreateComplaintDto {
  @IsOptional() @IsUUID() categoryId?: string;
  @IsOptional() @IsString() @MaxLength(120) categoryName?: string;
  @IsOptional() @IsString() @MaxLength(120) subcategory?: string;
  @IsString() @MinLength(3) @MaxLength(200) subject!: string;
  @IsString() @MinLength(10) @MaxLength(5000) description!: string;
  @IsOptional() @IsUUID() busId?: string;
  @IsOptional() @IsUUID() driverId?: string;
  @IsOptional() @IsString() @MaxLength(200) route?: string;
  @IsOptional() @IsDateString() incidentDate?: string;
  @IsOptional() @IsString() @MaxLength(20) incidentTime?: string;
  @IsOptional() @IsString() @MaxLength(200) location?: string;
  @IsOptional() @IsIn(SEVERITIES) severity?: string;
  @IsOptional() @IsIn(PRIORITIES) priority?: string;
}

export class UpdateComplaintStatusDto {
  @IsIn(COMPLAINT_STATUSES) status!: string;
  @IsOptional() @IsString() @MaxLength(1000) note?: string;
  @IsOptional() @IsString() @MaxLength(2000) resolution?: string;
}

export class AssignComplaintDto {
  @IsUUID() assigneeId!: string;
  @IsOptional() @IsString() @MaxLength(500) reason?: string;
}

export class DriverResponseDto {
  @IsString() @MinLength(5) @MaxLength(5000) explanation!: string;
}

export class CreateComplaintCategoryDto {
  @IsString() @IsNotEmpty() @MaxLength(120) name!: string;
  @IsOptional() @IsArray() @ArrayMaxSize(30) @IsString({ each: true }) subcategories?: string[];
}

export class InvestigationDto {
  @IsString() @MinLength(3) @MaxLength(200) title!: string;
  @IsOptional() @IsString() @MaxLength(5000) summary?: string;
  @IsOptional() @IsString() @MaxLength(5000) allegations?: string;
  @IsOptional() @IsString() @MaxLength(5000) objectives?: string;
  @IsOptional() @IsString() @MaxLength(5000) activities?: string;
  @IsOptional() @IsString() @MaxLength(5000) passengerInterview?: string;
  @IsOptional() @IsString() @MaxLength(5000) driverExplanation?: string;
  @IsOptional() @IsString() @MaxLength(5000) witnessInfo?: string;
  @IsOptional() @IsString() @MaxLength(5000) evidenceCollected?: string;
  @IsOptional() @IsString() @MaxLength(5000) findings?: string;
  @IsOptional() @IsString() @MaxLength(5000) conclusion?: string;
  @IsOptional() @IsString() @MaxLength(5000) recommendations?: string;
  @IsOptional() @IsIn(['DRAFT', 'SUBMITTED']) submit?: string;
}

export class FeedbackDto {
  @IsInt() @Min(1) @Max(5) rating!: number;
  @IsOptional() @IsString() @MaxLength(2000) comment?: string;
}

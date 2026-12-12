import { Body, Controller, Get, Param, ParseUUIDPipe, Patch, Post, Query, UseGuards } from '@nestjs/common';
import { UserRole } from '@prisma/client';
import { JwtAuthGuard } from '../auth/guards/jwt-auth.guard';
import { RolesGuard } from '../auth/guards/roles.guard';
import { Roles } from '../auth/decorators/roles.decorator';
import { CurrentUser } from '../auth/decorators/current-user.decorator';
import { ComplaintsService } from './complaints.service';
import { AssignComplaintDto, CreateComplaintDto, DriverResponseDto, FeedbackDto, InvestigationDto, UpdateComplaintStatusDto } from './dto/complaints.dto';

const ALL_ROLES = [
  UserRole.PASSENGER, UserRole.DRIVER, UserRole.SUPERVISOR,
  UserRole.COMPLAINTS_OFFICER, UserRole.COMPLAINTS_MANAGER, UserRole.ORG_HEAD, UserRole.ADMIN
];

@Controller('complaints')
@UseGuards(JwtAuthGuard, RolesGuard)
@Roles(...ALL_ROLES)
export class ComplaintsController {
  constructor(private readonly complaints: ComplaintsService) {}

  @Get('categories')
  categories() {
    return this.complaints.listCategories();
  }

  @Post()
  @Roles(UserRole.PASSENGER)
  submit(@Body() dto: CreateComplaintDto, @CurrentUser() user: { id: string }) {
    return this.complaints.submit(dto, user.id);
  }

  @Get('mine')
  @Roles(UserRole.PASSENGER)
  mine(@CurrentUser() user: { id: string }) {
    return this.complaints.listMine(user.id);
  }

  @Get('track/:reference')
  track(@Param('reference') reference: string, @Query('pin') pin: string) {
    return this.complaints.track(reference, pin || '');
  }

  @Get('summary')
  summary(@CurrentUser() user: { id: string; role: UserRole }) {
    return this.complaints.summary(user);
  }

  @Get()
  list(@CurrentUser() user: { id: string; role: UserRole }, @Query('status') status?: string, @Query('categoryId') categoryId?: string, @Query('busId') busId?: string) {
    return this.complaints.listForStaff(user, { status, categoryId, busId });
  }

  @Get(':id')
  getOne(@Param('id', ParseUUIDPipe) id: string, @CurrentUser() user: { id: string; role: UserRole }) {
    return this.complaints.getById(id, user);
  }

  @Patch(':id/status')
  updateStatus(@Param('id', ParseUUIDPipe) id: string, @Body() dto: UpdateComplaintStatusDto, @CurrentUser() user: { id: string; role: UserRole }) {
    return this.complaints.updateStatus(id, dto, user);
  }

  @Post(':id/assign')
  assign(@Param('id', ParseUUIDPipe) id: string, @Body() dto: AssignComplaintDto, @CurrentUser() user: { id: string; role: UserRole }) {
    return this.complaints.assign(id, dto, user);
  }

  @Post(':id/driver-response')
  @Roles(UserRole.DRIVER)
  driverResponse(@Param('id', ParseUUIDPipe) id: string, @Body() dto: DriverResponseDto, @CurrentUser() user: { id: string; role: UserRole }) {
    return this.complaints.driverResponse(id, dto, user);
  }

  @Post(':id/investigation')
  investigation(@Param('id', ParseUUIDPipe) id: string, @Body() dto: InvestigationDto, @CurrentUser() user: { id: string; role: UserRole }) {
    return this.complaints.upsertInvestigation(id, dto, user);
  }

  @Post(':id/feedback')
  @Roles(UserRole.PASSENGER)
  feedback(@Param('id', ParseUUIDPipe) id: string, @Body() dto: FeedbackDto, @CurrentUser() user: { id: string; role: UserRole }) {
    return this.complaints.submitFeedback(id, dto, user);
  }
}

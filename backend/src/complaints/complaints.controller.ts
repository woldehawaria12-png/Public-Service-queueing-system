import { BadRequestException, Body, Controller, Get, Param, ParseUUIDPipe, Patch, Post, Query, Res, UploadedFile, UseGuards, UseInterceptors } from '@nestjs/common';
import { FileInterceptor } from '@nestjs/platform-express';
import type { Response } from 'express';
import { UserRole } from '@prisma/client';
import { JwtAuthGuard } from '../auth/guards/jwt-auth.guard';
import { RolesGuard } from '../auth/guards/roles.guard';
import { Roles } from '../auth/decorators/roles.decorator';
import { CurrentUser } from '../auth/decorators/current-user.decorator';
import { Public } from '../auth/decorators/public.decorator';
import { ComplaintsService } from './complaints.service';
import { AssignComplaintDto, CreateComplaintCategoryDto, CreateComplaintDto, DriverResponseDto, FeedbackDto, InvestigationDto, UpdateComplaintStatusDto } from './dto/complaints.dto';
import { evidenceFileFilter, evidenceStorage } from './evidence-upload';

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

  @Post('categories')
  @Roles(UserRole.COMPLAINTS_MANAGER)
  createCategory(@Body() dto: CreateComplaintCategoryDto) {
    return this.complaints.createCategory(dto);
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
  @Public()
  @Roles()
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

  @Post(':id/attachments')
  @UseInterceptors(FileInterceptor('file', { storage: evidenceStorage, fileFilter: evidenceFileFilter, limits: { fileSize: 10 * 1024 * 1024 } }))
  addAttachment(@Param('id', ParseUUIDPipe) id: string, @UploadedFile() file: Express.Multer.File, @CurrentUser() user: { id: string; role: UserRole }) {
    if (!file) throw new BadRequestException('No file uploaded.');
    return this.complaints.addAttachment(id, file, user);
  }

  @Get('reports/export')
  async exportReport(
    @Query('format') format: string,
    @Query('from') from: string | undefined,
    @Query('to') to: string | undefined,
    @CurrentUser() user: { id: string; role: UserRole },
    @Res() res: Response
  ) {
    if (format !== 'csv' && format !== 'pdf') throw new BadRequestException('format must be csv or pdf.');
    const report = await this.complaints.exportReport(format, from, to, user);
    res.setHeader('Content-Type', report.contentType);
    res.setHeader('Content-Disposition', `attachment; filename="${report.filename}"`);
    res.send(report.body);
  }
}

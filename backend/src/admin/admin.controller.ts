import { Body, Controller, Get, Param, ParseUUIDPipe, Patch, Post, Query, UseGuards } from '@nestjs/common';
import { UserRole } from '@prisma/client';
import { JwtAuthGuard } from '../auth/guards/jwt-auth.guard';
import { RolesGuard } from '../auth/guards/roles.guard';
import { Roles } from '../auth/decorators/roles.decorator';
import { AdminService } from './admin.service';
import { CreateBusDto } from './dto/create-bus.dto';
import { CreateComplaintCategoryDto } from './dto/create-complaint-category.dto';
import { CreateSupervisorDto } from './dto/create-supervisor.dto';
import { ResetPasswordDto } from './dto/reset-password.dto';
import { UpdateBusDto } from './dto/update-bus.dto';

@Controller('admin')
@UseGuards(JwtAuthGuard, RolesGuard)
@Roles(UserRole.ADMIN)
export class AdminController {
  constructor(private readonly admin: AdminService) {}

  @Get('users')
  listUsers(@Query('role') role?: string) {
    return this.admin.listUsers(role);
  }

  @Post('users')
  createSupervisor(@Body() dto: CreateSupervisorDto) {
    return this.admin.createSupervisor(dto);
  }

  @Post('users/reset-password')
  resetPassword(@Body() dto: ResetPasswordDto) {
    return this.admin.resetPassword(dto);
  }

  @Get('complaint-categories')
  listComplaintCategories() {
    return this.admin.listComplaintCategories();
  }

  @Post('complaint-categories')
  createComplaintCategory(@Body() dto: CreateComplaintCategoryDto) {
    return this.admin.createComplaintCategory(dto);
  }

  @Post('buses')
  createBus(@Body() dto: CreateBusDto) {
    return this.admin.createBus(dto);
  }

  @Get('buses')
  listBuses() {
    return this.admin.listBuses();
  }

  @Patch('buses/:id')
  updateBus(@Param('id', ParseUUIDPipe) id: string, @Body() dto: UpdateBusDto) {
    return this.admin.updateBus(id, dto);
  }
}

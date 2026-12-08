import { BadRequestException, Body, Controller, Get, Param, ParseUUIDPipe, Patch, Query, UseGuards } from '@nestjs/common';
import { UserRole } from '@prisma/client';
import { JwtAuthGuard } from '../auth/guards/jwt-auth.guard';
import { RolesGuard } from '../auth/guards/roles.guard';
import { Roles } from '../auth/decorators/roles.decorator';
import { SupervisorService } from './supervisor.service';
import { UpdateQueueStatusDto } from './dto/update-queue-status.dto';

@Controller('supervisor')
@UseGuards(JwtAuthGuard, RolesGuard)
@Roles(UserRole.SUPERVISOR, UserRole.ADMIN)
export class SupervisorController {
  constructor(private readonly supervisor: SupervisorService) {}

  @Get('queues')
  listQueues(@Query('busId') busId: string, @Query('date') date?: string) {
    return this.supervisor.listQueues(busId, date);
  }

  @Patch('queues/:id')
  updateStatus(@Param('id', ParseUUIDPipe) id: string, @Body() dto: UpdateQueueStatusDto) {
    return this.supervisor.updateStatus(id, dto);
  }

  @Get('reports')
  report(@Query('period') period: string, @Query('busId') busId?: string) {
    if (period !== 'daily' && period !== 'weekly' && period !== 'monthly' && period !== 'yearly') {
      throw new BadRequestException('period must be daily, weekly, monthly or yearly.');
    }
    return this.supervisor.report(period, busId);
  }
}

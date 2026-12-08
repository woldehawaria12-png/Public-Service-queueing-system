import { Controller, Get } from '@nestjs/common';
import { PrismaService } from '../prisma/prisma.service';
@Controller('buses')
export class BusesController {
  constructor(private readonly prisma: PrismaService) {}
  @Get() list() { return this.prisma.bus.findMany({ where: { active: true }, orderBy: { sideNumber: 'asc' } }); }
}

import { BadRequestException, Body, Controller, Get, Post, Query } from '@nestjs/common';
import { CreateQueueDto } from './dto/create-queue.dto';
import { QueuesService } from './queues.service';
@Controller('queues')
export class QueuesController {
  constructor(private readonly queues: QueuesService) {}
  @Post() create(@Body() dto: CreateQueueDto) { return this.queues.create(dto); }
  @Get() list(@Query('busId') busId: string) { return this.queues.list(busId); }
  @Get('mine') mine(@Query('passengerId') passengerId: string) {
    if (!passengerId) throw new BadRequestException('passengerId query parameter is required.');
    return this.queues.mine(passengerId);
  }
}

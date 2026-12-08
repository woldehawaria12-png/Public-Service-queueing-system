import { BadRequestException, Injectable, NotFoundException } from '@nestjs/common';
import { QueueStatus } from '@prisma/client';
import { PrismaService } from '../prisma/prisma.service';
import { UpdateQueueStatusDto } from './dto/update-queue-status.dto';

const QUEUE_INCLUDE = {
  passenger: { select: { fullName: true, organization: true, phone: true } },
  bus: { select: { id: true, name: true, sideNumber: true, route: true } }
} as const;

function startOfDay(d: Date) {
  return new Date(Date.UTC(d.getUTCFullYear(), d.getUTCMonth(), d.getUTCDate()));
}

@Injectable()
export class SupervisorService {
  constructor(private readonly prisma: PrismaService) {}

  listQueues(busId: string, date?: string) {
    if (!busId) throw new BadRequestException('busId query parameter is required.');
    const serviceDate = date ? startOfDay(new Date(date)) : startOfDay(new Date());
    if (Number.isNaN(serviceDate.getTime())) throw new BadRequestException('Invalid date. Use YYYY-MM-DD.');
    return this.prisma.queue.findMany({
      where: { busId, serviceDate },
      orderBy: { queueNumber: 'asc' },
      include: QUEUE_INCLUDE
    });
  }

  async updateStatus(id: string, dto: UpdateQueueStatusDto) {
    const queue = await this.prisma.queue.findUnique({ where: { id } });
    if (!queue) throw new NotFoundException('Queue entry not found.');
    if (queue.status === QueueStatus.BOARDED || queue.status === QueueStatus.CANCELLED) {
      throw new BadRequestException(`Cannot change status of a ${queue.status.toLowerCase()} entry.`);
    }
    const now = new Date();
    return this.prisma.queue.update({
      where: { id },
      data: {
        status: dto.status,
        boardedAt: dto.status === QueueStatus.BOARDED ? now : queue.boardedAt,
        cancelledAt: dto.status === QueueStatus.CANCELLED ? now : queue.cancelledAt
      },
      include: QUEUE_INCLUDE
    });
  }

  async report(period: 'daily' | 'weekly' | 'monthly' | 'yearly', busId?: string) {
    const now = new Date();
    const today = startOfDay(now);
    let from: Date;
    if (period === 'daily') from = today;
    else if (period === 'weekly') from = new Date(today.getTime() - 6 * 24 * 60 * 60 * 1000);
    else if (period === 'monthly') from = new Date(today.getTime() - 29 * 24 * 60 * 60 * 1000);
    else from = new Date(today.getTime() - 364 * 24 * 60 * 60 * 1000);

    const queues = await this.prisma.queue.findMany({
      where: { serviceDate: { gte: from, lte: today }, ...(busId ? { busId } : {}) },
      select: {
        serviceDate: true,
        status: true,
        busId: true,
        bus: { select: { name: true, sideNumber: true } }
      }
    });

    const empty = () => ({ total: 0, waiting: 0, boarding: 0, boarded: 0, cancelled: 0 });
    const totals = empty();
    const byDayMap = new Map<string, ReturnType<typeof empty>>();
    const byBusMap = new Map<string, ReturnType<typeof empty> & { name: string; sideNumber: string }>();

    for (const q of queues) {
      const day = period === 'yearly' ? q.serviceDate.toISOString().slice(0, 7) : q.serviceDate.toISOString().slice(0, 10);
      const bump = (bucket: ReturnType<typeof empty>) => {
        bucket.total += 1;
        if (q.status === QueueStatus.WAITING) bucket.waiting += 1;
        else if (q.status === QueueStatus.BOARDING) bucket.boarding += 1;
        else if (q.status === QueueStatus.BOARDED) bucket.boarded += 1;
        else if (q.status === QueueStatus.CANCELLED) bucket.cancelled += 1;
      };
      bump(totals);
      if (!byDayMap.has(day)) byDayMap.set(day, empty());
      bump(byDayMap.get(day)!);
      if (!byBusMap.has(q.busId)) byBusMap.set(q.busId, { ...empty(), name: q.bus.name, sideNumber: q.bus.sideNumber });
      const busBucket = byBusMap.get(q.busId)!;
      busBucket.total += 1;
      if (q.status === QueueStatus.WAITING) busBucket.waiting += 1;
      else if (q.status === QueueStatus.BOARDING) busBucket.boarding += 1;
      else if (q.status === QueueStatus.BOARDED) busBucket.boarded += 1;
      else if (q.status === QueueStatus.CANCELLED) busBucket.cancelled += 1;
    }

    const byDay = [...byDayMap.entries()]
      .map(([date, s]) => ({ date, ...s }))
      .sort((a, b) => a.date.localeCompare(b.date));
    const byBus = [...byBusMap.entries()]
      .map(([busId, s]) => ({ busId, ...s }))
      .sort((a, b) => a.sideNumber.localeCompare(b.sideNumber));

    return {
      period,
      from: from.toISOString().slice(0, 10),
      to: today.toISOString().slice(0, 10),
      totals,
      byDay,
      byBus
    };
  }
}

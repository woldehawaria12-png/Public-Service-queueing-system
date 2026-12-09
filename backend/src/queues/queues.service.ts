import { BadRequestException, ConflictException, Injectable, NotFoundException } from '@nestjs/common';
import { Prisma, QueueStatus } from '@prisma/client';
import { PrismaService } from '../prisma/prisma.service';
import { CreateQueueDto } from './dto/create-queue.dto';

const MAX_QUEUE_PER_BUS_PER_DAY = 60;
const PASSENGER_COOLDOWN_HOURS = 11;
const PUBLIC_QUEUE_VISIBILITY_MS = 60 * 60 * 1000;
const PASSENGER_SELECT = { fullName: true, organization: true, photoUrl: true } as const;

@Injectable()
export class QueuesService {
  constructor(private readonly prisma: PrismaService) {}

  async create(dto: CreateQueueDto) {
    // Locking the bus row serializes queue creation requests for this bus across all app instances.
    // This prevents two simultaneous requests from both taking the same number or exceeding 60.
    try {
      return await this.prisma.$transaction(async (tx) => {
        const buses = await tx.$queryRaw<Array<{ id: string; active: boolean }>>`
          SELECT id, active FROM "Bus" WHERE id = ${dto.busId}::uuid FOR UPDATE
        `;
        if (!buses.length || !buses[0].active) throw new NotFoundException('Bus not found or inactive.');
        const passenger = await tx.user.findUnique({ where: { id: dto.passengerId } });
        if (!passenger || passenger.role !== 'PASSENGER') throw new NotFoundException('Passenger account not found.');

        const cooldownSince = new Date(Date.now() - PASSENGER_COOLDOWN_HOURS * 60 * 60 * 1000);
        const recentQueue = await tx.queue.findFirst({
          where: { passengerId: dto.passengerId, createdAt: { gt: cooldownSince } },
          orderBy: { createdAt: 'desc' }
        });
        if (recentQueue) {
          const nextAllowedAt = new Date(recentQueue.createdAt.getTime() + PASSENGER_COOLDOWN_HOURS * 60 * 60 * 1000);
          throw new ConflictException({ message: 'You can create another queue only after 11 hours.', nextAllowedAt });
        }

        const now = new Date();
        const serviceDate = new Date(Date.UTC(now.getFullYear(), now.getMonth(), now.getDate()));
        const count = await tx.queue.count({ where: { busId: dto.busId, serviceDate } });
        if (count >= MAX_QUEUE_PER_BUS_PER_DAY) throw new ConflictException('This bus queue has reached its limit of 60 passengers for today.');
        const last = await tx.queue.findFirst({ where: { busId: dto.busId, serviceDate }, orderBy: { queueNumber: 'desc' }, select: { queueNumber: true } });
        const queueNumber = (last?.queueNumber ?? 0) + 1;
        return tx.queue.create({
          data: { busId: dto.busId, passengerId: dto.passengerId, serviceDate, queueNumber },
          include: { passenger: { select: PASSENGER_SELECT }, bus: true }
        });
      }, { isolationLevel: Prisma.TransactionIsolationLevel.ReadCommitted, timeout: 15000 });
    } catch (error) {
      if (error instanceof ConflictException || error instanceof NotFoundException || error instanceof BadRequestException) throw error;
      if (error instanceof Prisma.PrismaClientKnownRequestError && error.code === 'P2002') throw new ConflictException('Queue number conflict. Please retry.');
      throw error;
    }
  }

  list(busId?: string) {
    const now = new Date();
    const serviceDate = new Date(Date.UTC(now.getFullYear(), now.getMonth(), now.getDate()));
    const visibleSince = new Date(now.getTime() - PUBLIC_QUEUE_VISIBILITY_MS);
    return this.prisma.queue.findMany({
      where: { serviceDate, createdAt: { gte: visibleSince }, ...(busId ? { busId } : {}) },
      orderBy: [{ busId: 'asc' }, { queueNumber: 'asc' }],
      include: {
        passenger: { select: PASSENGER_SELECT },
        bus: { select: { id: true, name: true, sideNumber: true, route: true } }
      }
    });
  }

  mine(passengerId: string) {
    if (!passengerId) throw new BadRequestException('passengerId query parameter is required.');
    return this.prisma.queue.findMany({
      where: { passengerId },
      orderBy: { createdAt: 'desc' },
      take: 50,
      include: {
        passenger: { select: PASSENGER_SELECT },
        bus: { select: { id: true, name: true, sideNumber: true, route: true } }
      }
    });
  }
}

import { Module } from '@nestjs/common';
import { PrismaModule } from './prisma/prisma.module';
import { QueuesModule } from './queues/queues.module';
import { BusesModule } from './buses/buses.module';
import { AuthModule } from './auth/auth.module';
@Module({ imports: [PrismaModule, QueuesModule, BusesModule, AuthModule] })
export class AppModule {}

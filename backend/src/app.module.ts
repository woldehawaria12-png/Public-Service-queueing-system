import { Module } from '@nestjs/common';
import { PrismaModule } from './prisma/prisma.module';
import { QueuesModule } from './queues/queues.module';
import { BusesModule } from './buses/buses.module';
import { AuthModule } from './auth/auth.module';
import { AdminModule } from './admin/admin.module';
import { SupervisorModule } from './supervisor/supervisor.module';
@Module({ imports: [PrismaModule, QueuesModule, BusesModule, AuthModule, AdminModule, SupervisorModule] })
export class AppModule {}

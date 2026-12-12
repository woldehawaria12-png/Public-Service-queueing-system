import { Module } from '@nestjs/common';
import { PrismaModule } from './prisma/prisma.module';
import { QueuesModule } from './queues/queues.module';
import { BusesModule } from './buses/buses.module';
import { AuthModule } from './auth/auth.module';
import { AdminModule } from './admin/admin.module';
import { SupervisorModule } from './supervisor/supervisor.module';
import { ComplaintsModule } from './complaints/complaints.module';
import { NotificationsModule } from './notifications/notifications.module';
@Module({ imports: [PrismaModule, QueuesModule, BusesModule, AuthModule, AdminModule, SupervisorModule, ComplaintsModule, NotificationsModule] })
export class AppModule {}

import { PrismaClient, UserRole, BusType } from '@prisma/client';
import * as bcrypt from 'bcryptjs';

const prisma = new PrismaClient();

async function main() {
  const passwordHash = await bcrypt.hash('ChangeMe123!', 12);

  const passenger = await prisma.user.upsert({
    where: { phone: '0911000000' },
    update: {},
    create: {
      fullName: 'Demo Passenger',
      phone: '0911000000',
      organization: 'Demo Organization',
      passwordHash,
      role: UserRole.PASSENGER
    }
  });

  const admin = await prisma.user.upsert({
    where: { phone: '0911999999' },
    update: {},
    create: {
      fullName: 'System Admin',
      phone: '0911999999',
      organization: 'System Administration',
      passwordHash,
      role: UserRole.ADMIN
    }
  });

  const bus = await prisma.bus.upsert({
    where: { sideNumber: '1001' },
    update: {},
    create: {
      name: 'Demo Bus',
      sideNumber: '1001',
      plateNumber: 'ET-DEMO-1001',
      busType: BusType.STANDARD,
      route: 'Addis Ababa - Demo Route',
      capacity: 60,
      driverFullName: 'Demo Driver',
      driverPhone: '0911000001'
    }
  });

  console.log({
    passengerId: passenger.id,
    adminId: admin.id,
    busId: bus.id,
    demoPassengerPhone: passenger.phone,
    adminPhone: admin.phone,
    demoPassword: 'ChangeMe123!'
  });
}

main()
  .catch((error) => {
    console.error(error);
    process.exit(1);
  })
  .finally(async () => prisma.$disconnect());

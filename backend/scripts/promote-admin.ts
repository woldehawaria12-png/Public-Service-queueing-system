import { PrismaClient } from '@prisma/client';
import * as bcrypt from 'bcryptjs';

// Usage: npx ts-node scripts/promote-admin.ts <phone> <newPassword>
// Run with DATABASE_URL pointing at the target database (e.g. Railway's).

const prisma = new PrismaClient();

async function main() {
  const [phone, password] = process.argv.slice(2);
  if (!phone || !password || password.length < 8) {
    console.error('Usage: npx ts-node scripts/promote-admin.ts <phone> <newPassword(min 8 chars)>');
    process.exit(1);
  }

  const passwordHash = await bcrypt.hash(password, 12);
  const user = await prisma.user.upsert({
    where: { phone: phone.trim() },
    update: { role: 'ADMIN', passwordHash, status: 'ACTIVE' },
    create: {
      fullName: 'Administrator',
      phone: phone.trim(),
      organization: 'Administration',
      passwordHash,
      role: 'ADMIN',
      status: 'ACTIVE'
    }
  });

  console.log(`Done. ${user.phone} (${user.fullName}) is now ADMIN.`);
  console.log('Log out and back in with this phone + password.');
}

main()
  .catch((e) => { console.error(e); process.exit(1); })
  .finally(() => prisma.$disconnect());

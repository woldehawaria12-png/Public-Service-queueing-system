const { PrismaClient } = require('@prisma/client');
const p = new PrismaClient();
const cats = [
  ['Driver misconduct', ['Rude behavior', 'Dangerous driving', 'Refusing passengers', 'Discrimination']],
  ['Service quality', ['Poor service', 'Lack of assistance', 'Unprofessional conduct']],
  ['Bus schedule', ['Late departure', 'Early departure', 'Cancellation']],
  ['Ticketing and payment', ['Overcharging', 'Incorrect fare', 'Payment disputes']],
  ['Safety and security', ['Accident', 'Harassment', 'Theft', 'Unsafe driving']],
  ['Vehicle condition', ['Dirty bus', 'Damaged seats', 'Overcrowding', 'Mechanical problems']],
  ['Route management', ['Wrong route', 'Unauthorized stops', 'Route deviation']],
  ['Passenger property', ['Lost property', 'Damaged property']],
  ['Accessibility', ['Failure to assist elderly or disabled passengers']],
  ['Other', ['General transportation complaints']]
];
(async () => {
  for (const [name, subs] of cats) {
    await p.complaintCategory.upsert({ where: { name }, update: {}, create: { name, subcategories: JSON.stringify(subs) } });
  }
  console.log('seeded', cats.length, 'categories');
  await p.$disconnect();
})().catch(e => { console.error(e.message); process.exit(1); });

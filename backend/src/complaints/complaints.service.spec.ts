import { BadRequestException, ForbiddenException, NotFoundException } from '@nestjs/common';
import { ComplaintsService } from './complaints.service';
import { PrismaService } from '../prisma/prisma.service';
import { NotificationsService } from '../notifications/notifications.service';

const COMPLAINT_ID = '11111111-1111-1111-1111-111111111111';
const PASSENGER_ID = '22222222-2222-2222-2222-222222222222';
const OFFICER_ID = '33333333-3333-3333-3333-333333333333';
const MANAGER_ID = '44444444-4444-4444-4444-444444444444';
const DRIVER_ID = '55555555-5555-5555-5555-555555555555';

function makeComplaint(overrides: Record<string, unknown> = {}) {
  return {
    id: COMPLAINT_ID,
    complaintNumber: 'CMP-20261212-0001',
    pin: '123456',
    subject: 'Rude driver',
    description: 'The driver was rude to passengers.',
    status: 'SUBMITTED',
    severity: 'MEDIUM',
    priority: 'NORMAL',
    passengerId: PASSENGER_ID,
    driverId: DRIVER_ID,
    assignedToId: null,
    resolution: null,
    createdAt: new Date(),
    ...overrides
  };
}

function makePrisma() {
  const prisma: Record<string, unknown> = {
    complaint: {
      findUnique: jest.fn(),
      findFirst: jest.fn(),
      findMany: jest.fn(),
      create: jest.fn(),
      update: jest.fn(),
      groupBy: jest.fn()
    },
    complaintStatusHistory: { create: jest.fn() },
    complaintCategory: { findUnique: jest.fn(), findMany: jest.fn() },
    bus: { findUnique: jest.fn() },
    user: { findUnique: jest.fn(), findFirst: jest.fn(), findMany: jest.fn() },
    driverResponse: { create: jest.fn() },
    complaintInvestigation: { findFirst: jest.fn(), create: jest.fn(), update: jest.fn() },
    complaintFeedback: { upsert: jest.fn() },
    complaintAttachment: { create: jest.fn() }
  };
  prisma.$transaction = jest.fn(async (fn: (tx: unknown) => unknown) => fn(prisma));
  return prisma as unknown as PrismaService;
}

function makeNotifications() {
  return {
    notify: jest.fn().mockResolvedValue(undefined),
    notifyMany: jest.fn().mockResolvedValue(undefined)
  } as unknown as NotificationsService;
}

describe('ComplaintsService', () => {
  let prisma: ReturnType<typeof makePrisma>;
  let notifications: ReturnType<typeof makeNotifications>;
  let service: ComplaintsService;

  beforeEach(() => {
    prisma = makePrisma();
    notifications = makeNotifications();
    service = new ComplaintsService(prisma, notifications);
  });

  describe('updateStatus role permissions', () => {
    it('rejects status change by PASSENGER role', async () => {
      (prisma.complaint.findUnique as jest.Mock).mockResolvedValue(makeComplaint());
      await expect(
        service.updateStatus(COMPLAINT_ID, { status: 'RESOLVED' } as never, { id: PASSENGER_ID, role: 'PASSENGER' })
      ).rejects.toBeInstanceOf(ForbiddenException);
    });

    it('rejects RESOLVED for COMPLAINTS_OFFICER', async () => {
      (prisma.complaint.findUnique as jest.Mock).mockResolvedValue(makeComplaint({ assignedToId: OFFICER_ID }));
      await expect(
        service.updateStatus(COMPLAINT_ID, { status: 'RESOLVED' } as never, { id: OFFICER_ID, role: 'COMPLAINTS_OFFICER' })
      ).rejects.toBeInstanceOf(ForbiddenException);
    });

    it('allows COMPLAINTS_MANAGER to resolve with resolution text', async () => {
      const complaint = makeComplaint({ status: 'INVESTIGATION_COMPLETED' });
      (prisma.complaint.findUnique as jest.Mock).mockResolvedValue(complaint);
      (prisma.complaint.update as jest.Mock).mockResolvedValue({ ...complaint, status: 'RESOLVED', passengerId: PASSENGER_ID, complaintNumber: complaint.complaintNumber });
      const result = await service.updateStatus(
        COMPLAINT_ID,
        { status: 'RESOLVED', resolution: 'Refund issued.' } as never,
        { id: MANAGER_ID, role: 'COMPLAINTS_MANAGER' }
      );
      expect(result.status).toBe('RESOLVED');
      expect(notifications.notify).toHaveBeenCalled();
    });

    it('requires a note when rejecting', async () => {
      (prisma.complaint.findUnique as jest.Mock).mockResolvedValue(makeComplaint());
      await expect(
        service.updateStatus(COMPLAINT_ID, { status: 'REJECTED' } as never, { id: MANAGER_ID, role: 'COMPLAINTS_MANAGER' })
      ).rejects.toBeInstanceOf(BadRequestException);
    });

    it('allows SUPERVISOR to move to UNDER_INVESTIGATION', async () => {
      const complaint = makeComplaint({ status: 'ASSIGNED', assignedToId: OFFICER_ID });
      (prisma.complaint.findUnique as jest.Mock).mockResolvedValue(complaint);
      (prisma.complaint.update as jest.Mock).mockResolvedValue({ ...complaint, status: 'UNDER_INVESTIGATION', passengerId: PASSENGER_ID, complaintNumber: complaint.complaintNumber });
      const result = await service.updateStatus(
        COMPLAINT_ID,
        { status: 'UNDER_INVESTIGATION' } as never,
        { id: OFFICER_ID, role: 'SUPERVISOR' }
      );
      expect(result.status).toBe('UNDER_INVESTIGATION');
    });
  });

  describe('assign permissions', () => {
    it('rejects assignment by non-manager roles', async () => {
      await expect(
        service.assign(COMPLAINT_ID, { assigneeId: OFFICER_ID } as never, { id: OFFICER_ID, role: 'COMPLAINTS_OFFICER' })
      ).rejects.toBeInstanceOf(ForbiddenException);
    });

    it('rejects assigning to a PASSENGER', async () => {
      (prisma.complaint.findUnique as jest.Mock).mockResolvedValue(makeComplaint());
      (prisma.user.findUnique as jest.Mock).mockResolvedValue({ id: PASSENGER_ID, role: 'PASSENGER', status: 'ACTIVE' });
      await expect(
        service.assign(COMPLAINT_ID, { assigneeId: PASSENGER_ID } as never, { id: MANAGER_ID, role: 'COMPLAINTS_MANAGER' })
      ).rejects.toBeInstanceOf(BadRequestException);
    });

    it('assigns to an active officer and notifies them', async () => {
      const complaint = makeComplaint();
      (prisma.complaint.findUnique as jest.Mock).mockResolvedValue(complaint);
      (prisma.user.findUnique as jest.Mock).mockResolvedValue({ id: OFFICER_ID, role: 'COMPLAINTS_OFFICER', status: 'ACTIVE' });
      (prisma.complaint.update as jest.Mock).mockResolvedValue({ ...complaint, status: 'ASSIGNED', assignedToId: OFFICER_ID, passengerId: PASSENGER_ID, complaintNumber: complaint.complaintNumber });
      const result = await service.assign(
        COMPLAINT_ID,
        { assigneeId: OFFICER_ID } as never,
        { id: MANAGER_ID, role: 'COMPLAINTS_MANAGER' }
      );
      expect(result.status).toBe('ASSIGNED');
      expect(notifications.notify).toHaveBeenCalledTimes(2);
    });
  });

  describe('driverResponse', () => {
    it('rejects non-driver roles', async () => {
      await expect(
        service.driverResponse(COMPLAINT_ID, { explanation: 'Not me.' } as never, { id: OFFICER_ID, role: 'COMPLAINTS_OFFICER' })
      ).rejects.toBeInstanceOf(ForbiddenException);
    });

    it('rejects driver not named on the complaint', async () => {
      (prisma.complaint.findUnique as jest.Mock).mockResolvedValue(makeComplaint({ driverId: DRIVER_ID }));
      await expect(
        service.driverResponse(COMPLAINT_ID, { explanation: 'Explanation here.' } as never, { id: '99999999-9999-9999-9999-999999999999', role: 'DRIVER' })
      ).rejects.toBeInstanceOf(ForbiddenException);
    });

    it('rejects response on closed complaint', async () => {
      (prisma.complaint.findUnique as jest.Mock).mockResolvedValue(makeComplaint({ status: 'CLOSED' }));
      await expect(
        service.driverResponse(COMPLAINT_ID, { explanation: 'Explanation here.' } as never, { id: DRIVER_ID, role: 'DRIVER' })
      ).rejects.toBeInstanceOf(BadRequestException);
    });
  });

  describe('track', () => {
    it('returns not found for wrong PIN', async () => {
      (prisma.complaint.findFirst as jest.Mock).mockResolvedValue(null);
      await expect(service.track('CMP-20261212-0001', '000000')).rejects.toBeInstanceOf(NotFoundException);
    });
  });
});

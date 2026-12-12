import { BadRequestException, ForbiddenException, Injectable, NotFoundException } from '@nestjs/common';
import { ComplaintStatus, Prisma, UserRole } from '@prisma/client';
import { randomInt, randomUUID } from 'crypto';
import { PrismaService } from '../prisma/prisma.service';
import { AssignComplaintDto, CreateComplaintDto, DriverResponseDto, FeedbackDto, InvestigationDto, UpdateComplaintStatusDto } from './dto/complaints.dto';

const COMPLAINT_INCLUDE = {
  passenger: { select: { id: true, fullName: true, phone: true, organization: true } },
  bus: { select: { id: true, name: true, sideNumber: true, plateNumber: true, route: true } },
  driver: { select: { id: true, fullName: true, phone: true } },
  category: { select: { id: true, name: true } },
  assignedTo: { select: { id: true, fullName: true, role: true } },
  investigations: { orderBy: { createdAt: 'desc' as const }, take: 1 },
  driverResponses: { orderBy: { createdAt: 'desc' as const } },
  feedback: true,
  statusHistory: { orderBy: { createdAt: 'desc' as const }, take: 20, include: { changedBy: { select: { fullName: true } } } }
} as const;

const MANAGER_ROLES: UserRole[] = ['ADMIN', 'COMPLAINTS_MANAGER'];
const INVESTIGATOR_ROLES: UserRole[] = ['SUPERVISOR', 'COMPLAINTS_OFFICER', 'COMPLAINTS_MANAGER', 'ADMIN'];

// Which statuses each role group may set directly.
const STATUS_PERMISSIONS: Record<string, ComplaintStatus[]> = {
  ADMIN: ['UNDER_REVIEW', 'ACCEPTED', 'REJECTED', 'ASSIGNED', 'ESCALATED', 'RESOLVED', 'CLOSED', 'RETURNED_FOR_REVISION', 'AWAITING_PASSENGER_INFORMATION'],
  COMPLAINTS_MANAGER: ['UNDER_REVIEW', 'ACCEPTED', 'REJECTED', 'ASSIGNED', 'ESCALATED', 'RESOLVED', 'CLOSED', 'RETURNED_FOR_REVISION', 'AWAITING_PASSENGER_INFORMATION'],
  ORG_HEAD: ['ESCALATED', 'RESOLVED', 'CLOSED', 'RETURNED_FOR_REVISION'],
  SUPERVISOR: ['UNDER_INVESTIGATION', 'INVESTIGATION_COMPLETED', 'AWAITING_DRIVER_RESPONSE'],
  COMPLAINTS_OFFICER: ['UNDER_INVESTIGATION', 'INVESTIGATION_COMPLETED', 'AWAITING_DRIVER_RESPONSE', 'RETURNED_FOR_REVISION']
};

@Injectable()
export class ComplaintsService {
  constructor(private readonly prisma: PrismaService) {}

  listCategories() {
    return this.prisma.complaintCategory.findMany({ where: { active: true }, orderBy: { name: 'asc' } });
  }

  async submit(dto: CreateComplaintDto, passengerId: string) {
    const category = await this.prisma.complaintCategory.findUnique({ where: { id: dto.categoryId } });
    if (!category || !category.active) throw new BadRequestException('Invalid complaint category.');
    if (dto.busId) {
      const bus = await this.prisma.bus.findUnique({ where: { id: dto.busId }, select: { id: true } });
      if (!bus) throw new BadRequestException('Selected bus does not exist.');
    }
    if (dto.driverId) {
      const driver = await this.prisma.user.findFirst({ where: { id: dto.driverId, role: 'DRIVER' }, select: { id: true } });
      if (!driver) throw new BadRequestException('Selected driver does not exist.');
    }

    const complaintNumber = await this.nextComplaintNumber();
    const pin = String(randomInt(0, 1000000)).padStart(6, '0');

    return this.prisma.$transaction(async (tx) => {
      const complaint = await tx.complaint.create({
        data: {
          complaintNumber,
          pin,
          subject: dto.subject.trim(),
          description: dto.description.trim(),
          categoryId: dto.categoryId,
          passengerId,
          busId: dto.busId || null,
          driverId: dto.driverId || null,
          route: dto.route?.trim() || null,
          incidentDate: dto.incidentDate ? new Date(dto.incidentDate) : null,
          incidentTime: dto.incidentTime || null,
          location: dto.location?.trim() || null,
          severity: (dto.severity as never) || 'MEDIUM',
          priority: (dto.priority as never) || 'NORMAL',
          status: 'SUBMITTED'
        },
        include: COMPLAINT_INCLUDE
      });
      await tx.complaintStatusHistory.create({
        data: { complaintId: complaint.id, toStatus: 'SUBMITTED', changedById: passengerId, note: 'Complaint submitted by passenger.' }
      });
      return complaint;
    });
  }

  private async nextComplaintNumber() {
    const now = new Date();
    const prefix = `CMP-${now.getFullYear()}${String(now.getMonth() + 1).padStart(2, '0')}${String(now.getDate()).padStart(2, '0')}-`;
    const last = await this.prisma.complaint.findFirst({
      where: { complaintNumber: { startsWith: prefix } },
      orderBy: { complaintNumber: 'desc' },
      select: { complaintNumber: true }
    });
    const seq = last ? parseInt(last.complaintNumber.slice(prefix.length), 10) + 1 : 1;
    return `${prefix}${String(seq).padStart(4, '0')}`;
  }

  listMine(passengerId: string) {
    return this.prisma.complaint.findMany({
      where: { passengerId },
      orderBy: { createdAt: 'desc' },
      take: 100,
      include: COMPLAINT_INCLUDE
    });
  }

  async track(reference: string, pin: string) {
    const complaint = await this.prisma.complaint.findFirst({
      where: {
        OR: [{ complaintNumber: reference.trim() }, { id: reference.trim() }],
        pin: pin.trim()
      },
      include: {
        category: { select: { name: true } },
        bus: { select: { sideNumber: true, name: true, route: true } },
        statusHistory: { orderBy: { createdAt: 'asc' }, select: { toStatus: true, createdAt: true, note: true } }
      }
    });
    if (!complaint) throw new NotFoundException('Complaint not found. Check the reference number and PIN.');
    return {
      complaintNumber: complaint.complaintNumber,
      subject: complaint.subject,
      status: complaint.status,
      category: complaint.category.name,
      bus: complaint.bus,
      createdAt: complaint.createdAt,
      resolution: complaint.status === 'RESOLVED' || complaint.status === 'CLOSED' ? complaint.resolution : null,
      history: complaint.statusHistory
    };
  }

  private canSeeAll(role: UserRole) {
    return ['ADMIN', 'COMPLAINTS_MANAGER', 'COMPLAINTS_OFFICER', 'ORG_HEAD', 'SUPERVISOR'].includes(role);
  }

  async listForStaff(user: { id: string; role: UserRole }, filters: { status?: string; categoryId?: string; busId?: string }) {
    const where: Prisma.ComplaintWhereInput = {};
    if (filters.status) where.status = filters.status as ComplaintStatus;
    if (filters.categoryId) where.categoryId = filters.categoryId;
    if (filters.busId) where.busId = filters.busId;

    if (user.role === 'DRIVER') {
      where.driverId = user.id;
    } else if (user.role === 'SUPERVISOR' || user.role === 'COMPLAINTS_OFFICER') {
      where.OR = [{ assignedToId: user.id }, { status: { in: ['SUBMITTED', 'UNDER_REVIEW'] } }];
    } else if (!this.canSeeAll(user.role)) {
      throw new ForbiddenException('You do not have access to complaints.');
    }

    return this.prisma.complaint.findMany({
      where,
      orderBy: { createdAt: 'desc' },
      take: 200,
      include: COMPLAINT_INCLUDE
    });
  }

  async getById(id: string, user: { id: string; role: UserRole }) {
    const complaint = await this.prisma.complaint.findUnique({ where: { id }, include: COMPLAINT_INCLUDE });
    if (!complaint) throw new NotFoundException('Complaint not found.');
    this.assertCanView(complaint, user);
    return complaint;
  }

  private assertCanView(complaint: { passengerId: string; driverId: string | null; assignedToId: string | null }, user: { id: string; role: UserRole }) {
    if (user.role === 'PASSENGER') {
      if (complaint.passengerId !== user.id) throw new ForbiddenException('You can only view your own complaints.');
      return;
    }
    if (user.role === 'DRIVER') {
      if (complaint.driverId !== user.id) throw new ForbiddenException('You can only view complaints concerning you.');
      return;
    }
    if (['SUPERVISOR', 'COMPLAINTS_OFFICER'].includes(user.role)) {
      if (complaint.assignedToId !== user.id && !['SUBMITTED', 'UNDER_REVIEW'].includes((complaint as { status?: string }).status ?? '')) {
        // allow viewing unassigned new complaints for triage
      }
      return;
    }
  }

  async updateStatus(id: string, dto: UpdateComplaintStatusDto, user: { id: string; role: UserRole }) {
    const complaint = await this.prisma.complaint.findUnique({ where: { id } });
    if (!complaint) throw new NotFoundException('Complaint not found.');
    const target = dto.status as ComplaintStatus;
    const allowed = STATUS_PERMISSIONS[user.role] ?? [];
    if (!allowed.includes(target)) {
      throw new ForbiddenException(`Your role cannot set status to ${target}.`);
    }
    if (target === 'REJECTED' && !dto.note) throw new BadRequestException('A reason is required when rejecting a complaint.');
    if (target === 'RETURNED_FOR_REVISION' && !dto.note) throw new BadRequestException('Comments are required when returning for revision.');

    return this.prisma.$transaction(async (tx) => {
      const updated = await tx.complaint.update({
        where: { id },
        data: {
          status: target,
          resolution: dto.resolution ?? complaint.resolution
        },
        include: COMPLAINT_INCLUDE
      });
      await tx.complaintStatusHistory.create({
        data: { complaintId: id, fromStatus: complaint.status, toStatus: target, note: dto.note, changedById: user.id }
      });
      return updated;
    });
  }

  async assign(id: string, dto: AssignComplaintDto, user: { id: string; role: UserRole }) {
    if (!MANAGER_ROLES.includes(user.role) && user.role !== 'ORG_HEAD') {
      throw new ForbiddenException('Only complaints managers can assign complaints.');
    }
    const assignee = await this.prisma.user.findUnique({ where: { id: dto.assigneeId }, select: { id: true, role: true, status: true } });
    if (!assignee || assignee.status !== 'ACTIVE') throw new BadRequestException('Assignee not found or inactive.');
    if (!INVESTIGATOR_ROLES.includes(assignee.role)) throw new BadRequestException('Assignee must be a supervisor, complaints officer, or manager.');

    const complaint = await this.prisma.complaint.findUnique({ where: { id } });
    if (!complaint) throw new NotFoundException('Complaint not found.');

    return this.prisma.$transaction(async (tx) => {
      const updated = await tx.complaint.update({
        where: { id },
        data: { assignedToId: dto.assigneeId, status: 'ASSIGNED' },
        include: COMPLAINT_INCLUDE
      });
      await tx.complaintStatusHistory.create({
        data: {
          complaintId: id,
          fromStatus: complaint.status,
          toStatus: 'ASSIGNED',
          note: dto.reason || `Assigned to ${assignee.role}.`,
          changedById: user.id
        }
      });
      return updated;
    });
  }

  async driverResponse(id: string, dto: DriverResponseDto, user: { id: string; role: UserRole }) {
    if (user.role !== 'DRIVER') throw new ForbiddenException('Only drivers can submit explanations.');
    const complaint = await this.prisma.complaint.findUnique({ where: { id } });
    if (!complaint) throw new NotFoundException('Complaint not found.');
    if (complaint.driverId !== user.id) throw new ForbiddenException('This complaint is not assigned to you.');
    if (['CLOSED', 'RESOLVED'].includes(complaint.status)) throw new BadRequestException('This complaint is already closed.');

    return this.prisma.$transaction(async (tx) => {
      const response = await tx.driverResponse.create({
        data: { complaintId: id, driverId: user.id, explanation: dto.explanation.trim() }
      });
      await tx.complaint.update({
        where: { id },
        data: { status: 'UNDER_INVESTIGATION' }
      });
      await tx.complaintStatusHistory.create({
        data: { complaintId: id, fromStatus: complaint.status, toStatus: 'UNDER_INVESTIGATION', note: 'Driver submitted explanation.', changedById: user.id }
      });
      return response;
    });
  }

  async upsertInvestigation(id: string, dto: InvestigationDto, user: { id: string; role: UserRole }) {
    if (!INVESTIGATOR_ROLES.includes(user.role)) throw new ForbiddenException('You cannot create investigations.');
    const complaint = await this.prisma.complaint.findUnique({ where: { id } });
    if (!complaint) throw new NotFoundException('Complaint not found.');
    if (user.role === 'SUPERVISOR' || user.role === 'COMPLAINTS_OFFICER') {
      if (complaint.assignedToId !== user.id) throw new ForbiddenException('This complaint is not assigned to you.');
    }

    const submit = dto.submit === 'SUBMITTED';
    if (submit && (!dto.findings || !dto.recommendations)) {
      throw new BadRequestException('Findings and recommendations are required before submitting the investigation.');
    }

    return this.prisma.$transaction(async (tx) => {
      const existing = await tx.complaintInvestigation.findFirst({ where: { complaintId: id }, orderBy: { createdAt: 'desc' } });
      const data = {
        title: dto.title.trim(),
        summary: dto.summary, allegations: dto.allegations, objectives: dto.objectives,
        activities: dto.activities, passengerInterview: dto.passengerInterview,
        driverExplanation: dto.driverExplanation, witnessInfo: dto.witnessInfo,
        evidenceCollected: dto.evidenceCollected, findings: dto.findings,
        conclusion: dto.conclusion, recommendations: dto.recommendations,
        status: (submit ? 'SUBMITTED' : 'DRAFT') as never,
        investigatorId: user.id
      };
      const investigation = existing
        ? await tx.complaintInvestigation.update({ where: { id: existing.id }, data })
        : await tx.complaintInvestigation.create({ data: { ...data, complaintId: id } });

      if (submit) {
        await tx.complaint.update({ where: { id }, data: { status: 'INVESTIGATION_COMPLETED' } });
        await tx.complaintStatusHistory.create({
          data: { complaintId: id, fromStatus: complaint.status, toStatus: 'INVESTIGATION_COMPLETED', note: 'Investigation report submitted.', changedById: user.id }
        });
      } else if (complaint.status === 'ASSIGNED' || complaint.status === 'AWAITING_DRIVER_RESPONSE') {
        await tx.complaint.update({ where: { id }, data: { status: 'UNDER_INVESTIGATION' } });
        await tx.complaintStatusHistory.create({
          data: { complaintId: id, fromStatus: complaint.status, toStatus: 'UNDER_INVESTIGATION', note: 'Investigation started.', changedById: user.id }
        });
      }
      return investigation;
    });
  }

  async submitFeedback(id: string, dto: FeedbackDto, user: { id: string; role: UserRole }) {
    const complaint = await this.prisma.complaint.findUnique({ where: { id } });
    if (!complaint) throw new NotFoundException('Complaint not found.');
    if (complaint.passengerId !== user.id) throw new ForbiddenException('Only the passenger can rate this complaint.');
    if (!['RESOLVED', 'CLOSED'].includes(complaint.status)) throw new BadRequestException('Feedback is allowed only after resolution.');

    return this.prisma.complaintFeedback.upsert({
      where: { complaintId: id },
      update: { rating: dto.rating, comment: dto.comment },
      create: { complaintId: id, passengerId: user.id, rating: dto.rating, comment: dto.comment }
    });
  }

  async summary(user: { id: string; role: UserRole }) {
    const where: Prisma.ComplaintWhereInput = {};
    if (user.role === 'DRIVER') where.driverId = user.id;
    else if (user.role === 'SUPERVISOR' || user.role === 'COMPLAINTS_OFFICER') {
      where.OR = [{ assignedToId: user.id }, { status: { in: ['SUBMITTED', 'UNDER_REVIEW'] } }];
    } else if (user.role === 'PASSENGER') {
      where.passengerId = user.id;
    }

    const grouped = await this.prisma.complaint.groupBy({ by: ['status'], where, _count: { _all: true } });
    const byCategory = await this.prisma.complaint.groupBy({ by: ['categoryId'], where, _count: { _all: true } });
    const categories = await this.prisma.complaintCategory.findMany({ select: { id: true, name: true } });
    const categoryNames = new Map(categories.map(c => [c.id, c.name]));
    const total = grouped.reduce((s, g) => s + g._count._all, 0);
    const count = (s: string) => grouped.find(g => g.status === s)?._count._all ?? 0;

    return {
      total,
      submitted: count('SUBMITTED'),
      underReview: count('UNDER_REVIEW') + count('ACCEPTED') + count('ASSIGNED'),
      underInvestigation: count('UNDER_INVESTIGATION') + count('AWAITING_DRIVER_RESPONSE'),
      resolved: count('RESOLVED') + count('CLOSED'),
      rejected: count('REJECTED'),
      escalated: count('ESCALATED'),
      byCategory: byCategory.map(c => ({ name: categoryNames.get(c.categoryId) ?? 'Unknown', count: c._count._all }))
    };
  }
}

import { ConflictException, Injectable, NotFoundException } from '@nestjs/common';
import * as bcrypt from 'bcryptjs';
import { Prisma, UserRole } from '@prisma/client';
import { PrismaService } from '../prisma/prisma.service';
import { CreateBusDto } from './dto/create-bus.dto';
import { CreateComplaintCategoryDto } from './dto/create-complaint-category.dto';
import { CreateSupervisorDto } from './dto/create-supervisor.dto';
import { ResetPasswordDto } from './dto/reset-password.dto';
import { UpdateBusDto } from './dto/update-bus.dto';

const USER_SELECT = { id: true, fullName: true, phone: true, organization: true, role: true, status: true, createdAt: true } as const;

@Injectable()
export class AdminService {
  constructor(private readonly prisma: PrismaService) {}

  listUsers(role?: string) {
    const where: Prisma.UserWhereInput = {};
    if (['ADMIN', 'SUPERVISOR', 'PASSENGER', 'DRIVER', 'COMPLAINTS_OFFICER', 'COMPLAINTS_MANAGER', 'ORG_HEAD'].includes(role ?? '')) where.role = role as UserRole;
    return this.prisma.user.findMany({ where, select: USER_SELECT, orderBy: { createdAt: 'desc' } });
  }

  async createSupervisor(dto: CreateSupervisorDto) {
    const phone = dto.phone.trim();
    const existing = await this.prisma.user.findUnique({ where: { phone } });
    if (existing) throw new ConflictException('A user with this phone number already exists.');

    const passwordHash = await bcrypt.hash(dto.password, 12);
    return this.prisma.user.create({
      data: {
        fullName: dto.fullName.trim(),
        phone,
        organization: dto.organization?.trim() ?? '',
        passwordHash,
        role: (dto.role as never) || 'SUPERVISOR'
      },
      select: USER_SELECT
    });
  }

  async resetPassword(dto: ResetPasswordDto) {
    const user = await this.prisma.user.findUnique({ where: { id: dto.userId }, select: { id: true } });
    if (!user) throw new NotFoundException('User not found.');
    const passwordHash = await bcrypt.hash(dto.newPassword, 12);
    await this.prisma.user.update({ where: { id: dto.userId }, data: { passwordHash } });
    return { message: 'Password reset successfully.' };
  }

  listComplaintCategories() {
    return this.prisma.complaintCategory.findMany({ orderBy: { name: 'asc' } });
  }

  async createComplaintCategory(dto: CreateComplaintCategoryDto) {
    const name = dto.name.trim();
    const existing = await this.prisma.complaintCategory.findUnique({ where: { name } });
    if (existing) throw new ConflictException('A category with this name already exists.');
    return this.prisma.complaintCategory.create({
      data: {
        name,
        subcategories: JSON.stringify((dto.subcategories ?? []).map(s => s.trim()).filter(Boolean))
      }
    });
  }

  async createBus(dto: CreateBusDto) {
    try {
      return await this.prisma.bus.create({
        data: {
          name: dto.name.trim(),
          sideNumber: dto.sideNumber.trim(),
          plateNumber: dto.plateNumber.trim(),
          busType: dto.busType,
          route: dto.route.trim(),
          capacity: dto.capacity,
          driverFullName: dto.driverFullName?.trim() || null,
          driverPhone: dto.driverPhone?.trim() || null
        }
      });
    } catch (error) {
      if (error instanceof Prisma.PrismaClientKnownRequestError && error.code === 'P2002') {
        throw new ConflictException('A bus with this side number or plate number already exists.');
      }
      throw error;
    }
  }

  listBuses() {
    return this.prisma.bus.findMany({ orderBy: { sideNumber: 'asc' } });
  }

  async updateBus(id: string, dto: UpdateBusDto) {
    const bus = await this.prisma.bus.findUnique({ where: { id } });
    if (!bus) throw new NotFoundException('Bus not found.');
    try {
      return await this.prisma.bus.update({
        where: { id },
        data: {
          name: dto.name?.trim(),
          sideNumber: dto.sideNumber?.trim(),
          plateNumber: dto.plateNumber?.trim(),
          busType: dto.busType,
          route: dto.route?.trim(),
          capacity: dto.capacity,
          driverFullName: dto.driverFullName === undefined ? undefined : dto.driverFullName.trim() || null,
          driverPhone: dto.driverPhone === undefined ? undefined : dto.driverPhone.trim() || null,
          active: dto.active
        }
      });
    } catch (error) {
      if (error instanceof Prisma.PrismaClientKnownRequestError && error.code === 'P2002') {
        throw new ConflictException('A bus with this side number or plate number already exists.');
      }
      throw error;
    }
  }
}

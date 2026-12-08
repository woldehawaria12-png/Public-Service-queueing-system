import { ConflictException, Injectable, UnauthorizedException } from '@nestjs/common';
import { JwtService } from '@nestjs/jwt';
import * as bcrypt from 'bcryptjs';
import { PrismaService } from '../prisma/prisma.service';
import { RegisterDto } from './dto/register.dto';
import { LoginDto } from './dto/login.dto';

@Injectable()
export class AuthService {
  constructor(
    private readonly prisma: PrismaService,
    private readonly jwt: JwtService
  ) {}

  async register(dto: RegisterDto, photoUrl?: string) {
    const phone = dto.phone.trim();
    const existing = await this.prisma.user.findUnique({ where: { phone } });
    if (existing) throw new ConflictException('An account with this phone number already exists.');

    const passwordHash = await bcrypt.hash(dto.password, 12);
    const user = await this.prisma.user.create({
      data: {
        fullName: dto.fullName.trim(),
        phone,
        organization: dto.organization?.trim() ?? '',
        passwordHash,
        photoUrl: photoUrl ?? null,
        role: 'PASSENGER'
      },
      select: { id: true, fullName: true, phone: true, organization: true, role: true }
    });

    return { user, token: this.signToken(user) };
  }

  async login(dto: LoginDto) {
    const user = await this.prisma.user.findUnique({ where: { phone: dto.phone.trim() } });
    if (!user || user.status !== 'ACTIVE') throw new UnauthorizedException('Invalid phone number or password.');

    const valid = await bcrypt.compare(dto.password, user.passwordHash);
    if (!valid) throw new UnauthorizedException('Invalid phone number or password.');

    return {
      user: { id: user.id, fullName: user.fullName, phone: user.phone, organization: user.organization, role: user.role, photoUrl: user.photoUrl },
      token: this.signToken(user)
    };
  }

  private signToken(user: { id: string; role: string }) {
    return this.jwt.sign({ sub: user.id, role: user.role }, { expiresIn: '7d' });
  }
}

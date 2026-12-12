import { Injectable, Logger } from '@nestjs/common';
import * as nodemailer from 'nodemailer';
import { PrismaService } from '../prisma/prisma.service';

export interface NotifyInput {
  userId: string;
  title: string;
  message: string;
  link?: string;
}

@Injectable()
export class NotificationsService {
  private readonly logger = new Logger(NotificationsService.name);
  private transporter: nodemailer.Transporter | null = null;

  constructor(private readonly prisma: PrismaService) {
    if (process.env.SMTP_HOST) {
      this.transporter = nodemailer.createTransport({
        host: process.env.SMTP_HOST,
        port: Number(process.env.SMTP_PORT || 587),
        secure: process.env.SMTP_SECURE === 'true',
        auth: process.env.SMTP_USER ? { user: process.env.SMTP_USER, pass: process.env.SMTP_PASS } : undefined
      });
    }
  }

  async notify(input: NotifyInput) {
    try {
      await this.prisma.notification.create({
        data: { userId: input.userId, title: input.title, message: input.message, link: input.link }
      });
    } catch (err) {
      this.logger.warn(`In-app notification failed: ${(err as Error).message}`);
    }
    void this.sendEmail(input.userId, input.title, input.message);
    void this.sendSms(input.userId, `${input.title}: ${input.message}`);
  }

  async notifyMany(inputs: NotifyInput[]) {
    await Promise.all(inputs.map(i => this.notify(i)));
  }

  private async sendEmail(userId: string, title: string, message: string) {
    if (!this.transporter || !process.env.SMTP_FROM) return;
    try {
      const user = await this.prisma.user.findUnique({ where: { id: userId }, select: { phone: true } });
      // Email address is optional; users without one are skipped.
      const email = process.env.NOTIFY_EMAIL_OVERRIDE;
      if (!email) return;
      await this.transporter.sendMail({
        from: process.env.SMTP_FROM,
        to: email,
        subject: title,
        text: message
      });
    } catch (err) {
      this.logger.warn(`Email notification failed: ${(err as Error).message}`);
    }
  }

  private async sendSms(userId: string, message: string) {
    const webhook = process.env.SMS_WEBHOOK_URL;
    if (!webhook) return;
    try {
      const user = await this.prisma.user.findUnique({ where: { id: userId }, select: { phone: true } });
      if (!user?.phone) return;
      await fetch(webhook, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ to: user.phone, message })
      });
    } catch (err) {
      this.logger.warn(`SMS notification failed: ${(err as Error).message}`);
    }
  }

  listMine(userId: string) {
    return this.prisma.notification.findMany({
      where: { userId },
      orderBy: { createdAt: 'desc' },
      take: 50
    });
  }

  unreadCount(userId: string) {
    return this.prisma.notification.count({ where: { userId, read: false } });
  }

  async markRead(id: string, userId: string) {
    const n = await this.prisma.notification.findFirst({ where: { id, userId } });
    if (!n) return null;
    return this.prisma.notification.update({ where: { id }, data: { read: true } });
  }

  async markAllRead(userId: string) {
    await this.prisma.notification.updateMany({ where: { userId, read: false }, data: { read: true } });
    return { ok: true };
  }
}

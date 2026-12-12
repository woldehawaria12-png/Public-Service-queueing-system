import { BadRequestException, Body, Controller, Get, Post, UploadedFile, UseGuards, UseInterceptors } from '@nestjs/common';
import { FileInterceptor } from '@nestjs/platform-express';
import { AuthService } from './auth.service';
import { RegisterDto } from './dto/register.dto';
import { LoginDto } from './dto/login.dto';
import { JwtAuthGuard } from './guards/jwt-auth.guard';
import { CurrentUser } from './decorators/current-user.decorator';
import { imageFileFilter, photoStorage } from './photo-upload';
import { publicFileUrl } from '../storage/upload-storage';

@Controller('auth')
export class AuthController {
  constructor(private readonly auth: AuthService) {}

  @Post('register')
  @UseInterceptors(FileInterceptor('photo', {
    storage: photoStorage,
    limits: { fileSize: 2 * 1024 * 1024 },
    fileFilter: imageFileFilter
  }))
  register(@Body() dto: RegisterDto, @UploadedFile() photo?: { filename: string }) {
    if (photo && !photo.filename) throw new BadRequestException('Invalid photo upload.');
    return this.auth.register(dto, photo ? publicFileUrl(photo.filename) : undefined);
  }

  @Post('login')
  login(@Body() dto: LoginDto) {
    return this.auth.login(dto);
  }

  @Get('me')
  @UseGuards(JwtAuthGuard)
  me(@CurrentUser() user: { id: string; role: string }) {
    return user;
  }
}

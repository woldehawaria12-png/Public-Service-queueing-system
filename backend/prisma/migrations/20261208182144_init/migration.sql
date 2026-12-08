-- CreateEnum
CREATE TYPE "UserRole" AS ENUM ('ADMIN', 'SUPERVISOR', 'PASSENGER');

-- CreateEnum
CREATE TYPE "UserStatus" AS ENUM ('ACTIVE', 'INACTIVE', 'SUSPENDED');

-- CreateEnum
CREATE TYPE "QueueStatus" AS ENUM ('WAITING', 'BOARDING', 'BOARDED', 'CANCELLED');

-- CreateEnum
CREATE TYPE "BusType" AS ENUM ('STANDARD', 'MINIBUS', 'COACH', 'OTHER');

-- CreateTable
CREATE TABLE "User" (
    "id" UUID NOT NULL,
    "fullName" TEXT NOT NULL,
    "phone" VARCHAR(20) NOT NULL,
    "organization" TEXT NOT NULL DEFAULT '',
    "photoUrl" TEXT,
    "passwordHash" TEXT NOT NULL,
    "role" "UserRole" NOT NULL DEFAULT 'PASSENGER',
    "status" "UserStatus" NOT NULL DEFAULT 'ACTIVE',
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL,

    CONSTRAINT "User_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "Bus" (
    "id" UUID NOT NULL,
    "name" TEXT NOT NULL,
    "sideNumber" VARCHAR(4) NOT NULL,
    "plateNumber" TEXT NOT NULL,
    "busType" "BusType" NOT NULL DEFAULT 'STANDARD',
    "route" TEXT NOT NULL,
    "capacity" INTEGER NOT NULL DEFAULT 60,
    "driverFullName" TEXT,
    "driverPhone" VARCHAR(20),
    "active" BOOLEAN NOT NULL DEFAULT true,
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL,

    CONSTRAINT "Bus_pkey" PRIMARY KEY ("id")
);

-- CreateTable
CREATE TABLE "Queue" (
    "id" UUID NOT NULL,
    "queueNumber" INTEGER NOT NULL,
    "serviceDate" DATE NOT NULL,
    "status" "QueueStatus" NOT NULL DEFAULT 'WAITING',
    "createdAt" TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "updatedAt" TIMESTAMP(3) NOT NULL,
    "boardedAt" TIMESTAMP(3),
    "cancelledAt" TIMESTAMP(3),
    "passengerId" UUID NOT NULL,
    "busId" UUID NOT NULL,
    "createdById" UUID,

    CONSTRAINT "Queue_pkey" PRIMARY KEY ("id")
);

-- CreateIndex
CREATE UNIQUE INDEX "User_phone_key" ON "User"("phone");

-- CreateIndex
CREATE INDEX "User_role_status_idx" ON "User"("role", "status");

-- CreateIndex
CREATE UNIQUE INDEX "Bus_sideNumber_key" ON "Bus"("sideNumber");

-- CreateIndex
CREATE UNIQUE INDEX "Bus_plateNumber_key" ON "Bus"("plateNumber");

-- CreateIndex
CREATE INDEX "Bus_active_sideNumber_idx" ON "Bus"("active", "sideNumber");

-- CreateIndex
CREATE INDEX "Queue_passengerId_createdAt_idx" ON "Queue"("passengerId", "createdAt");

-- CreateIndex
CREATE INDEX "Queue_busId_serviceDate_queueNumber_idx" ON "Queue"("busId", "serviceDate", "queueNumber");

-- CreateIndex
CREATE INDEX "Queue_serviceDate_status_idx" ON "Queue"("serviceDate", "status");

-- CreateIndex
CREATE UNIQUE INDEX "Queue_busId_serviceDate_queueNumber_key" ON "Queue"("busId", "serviceDate", "queueNumber");

-- AddForeignKey
ALTER TABLE "Queue" ADD CONSTRAINT "Queue_passengerId_fkey" FOREIGN KEY ("passengerId") REFERENCES "User"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Queue" ADD CONSTRAINT "Queue_busId_fkey" FOREIGN KEY ("busId") REFERENCES "Bus"("id") ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE "Queue" ADD CONSTRAINT "Queue_createdById_fkey" FOREIGN KEY ("createdById") REFERENCES "User"("id") ON DELETE SET NULL ON UPDATE CASCADE;

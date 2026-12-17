# Bus Queue & Ticketing System — User Manual

## User Roles

| Role | Description |
|---|---|
| **PASSENGER** | Regular user — takes a queue ticket, files complaints, tracks reports |
| **DRIVER** | Bus driver — enters professional/driver information |
| **SUPERVISOR** | Supervisor — monitors and manages daily queue operations |
| **COMPLAINTS_OFFICER** | Complaint officer — receives and responds to complaints |
| **COMPLAINTS_MANAGER** | Complaint manager — manages cases, exports reports |
| **ORG_HEAD** | Organization head — approves or rejects Public Bus ID requests |
| **RECORD_OFFICER** | Record officer — schedules appointments for approved Bus ID requests |
| **ADMIN** | System administrator — manages users, buses, and report approvals |

---

## 1. Login & Registration

### Log In
1. Open the website and click **Login**
2. Enter your phone number (username) and password
3. Click **Sign In** — you will be taken to your dashboard

### Register
1. Click **Register**
2. Enter your full name, phone number, and select your role
3. Click **Register** — you can log in immediately

### Public Bus ID Request
1. On the login page, click **Public Bus ID Request**
2. Fill in your name, phone number, address, and upload required documents (photo, ID, etc.)
3. Click **Submit Request** — you will receive a request number (e.g. `PBI-20261216-0001`). **Save this number**
4. After ORG_HEAD approves the request, RECORD_OFFICER will schedule an appointment

### Track Appointment
1. On the login page, click **Track Appointment**
2. Enter your request number (PBI-...)
3. Your appointment date and time will be displayed

---

## 2. Queue Board & Ticket

### Queue Board (`/queues`)
1. Shows all of today's queues
2. Displays queue number, passenger name, time, and status
3. Click any row to open that passenger's ticket

### Ticket (`/ticket`)
1. Shows the institution name, photo, and queue number
2. Click **Print** or take a screenshot to show at the boarding area
3. Maximum 60 queues per bus per day (enforced by the system)

---

## 3. Announcements

- **View**: All users can read announcements
- **Notify**: When ADMIN creates a new announcement, all users receive a notification
- **Create**: ADMIN creates announcements with a title and content

---

## 4. Notifications

- Shows your personal notifications (complaint updates, appointments, announcements)
- The unread count 🔔 appears automatically on the bell icon
- Click any notification to go to the related page
- You can mark all as read

---

## 5. Complaints

### File a Complaint (PASSENGER and all users)
1. Click **File Complaint**
2. Enter subject, detailed description, and select a category
3. Upload photo/document if needed
4. Click **Submit** — you will get a tracking number

### Track a Complaint
1. Click **Track Complaint**
2. Enter your tracking number
3. View the complaint status and officer responses

### For Complaints Officer / Manager
1. Click **Complaints** — shows all received complaints
2. Click a complaint to see details
3. **Accept** → moves to in-progress
4. **Reply** → write a response → the user receives a notification
5. **Close** → the case is resolved
6. **Export Report** → download monthly/daily reports (Excel/PDF)

---

## 6. Reports

### Submit a Report (`/reports/new`)
1. Fill in the public service report (appointment date, announcement, etc.)
2. Click **Submit** — ADMIN will review it

### Track a Report (`/reports/track`)
1. Enter your report number
2. View the current status

### Public Service Reports (ADMIN)
1. Click **Reports** — shows all submitted reports
2. Click **Approve** or **Reject**
3. Once approved with an appointment date, the user receives a notification

---

## 7. Organization Head (ORG_HEAD) — Bus ID Requests

1. Open **Public Bus ID Requests**
2. Shows all submitted requests (name, documents, status)
3. Click **Approve** → the request becomes visible to RECORD_OFFICER
4. Click **Reject** → enter a reason → the user receives a notification

> ADMIN cannot see this page.

---

## 8. Record Officer — Appointments

1. Open **Appointments** — shows requests approved by ORG_HEAD
2. Click a request to view the uploaded documents
3. Click **Schedule Appointment** → pick a date and time → **Save**
4. The user receives a notification and SMS with the appointment details

---

## 9. Supervisor

1. Open **Dashboard** — shows today's queues
2. Change queue status (Active / Completed / Cancelled)
3. Open **Reports** — view queue statistics

---

## 10. Administrator (ADMIN)

### Users
1. Click **Users** — shows all registered users
2. Click **New User** → enter name, phone, role → **Create**
3. Click a user to change their role or **Deactivate** them

### Buses
1. Click **Buses** — manage bus details
2. Click **New Bus** → enter bus number, route, and select a board
3. Click a bus to see its current queue

### Reports
1. Click **Reports** — review and approve/reject public service reports

---

## 11. Push Notifications — All Users

> Notifications appear on your phone like an SMS or YouTube link.

### Enable (one-time)
1. Log in → a banner appears at the top: **🔔 Enable notifications?**
2. Click **Enable** → your phone asks for permission → tap **Allow**
3. Or click your profile photo → **🔔 Enable Notifications**

### Test
- Click your profile photo → **🧪 Send Test** → a test notification arrives on your phone

### When a notification arrives
- Tap the notification → the app opens on the related page

### For iPhone users
1. Open the site in Safari → tap **Share** → **Add to Home Screen**
2. Open the app from the new home screen icon
3. Then enable notifications

---

## 12. System Rules

- Maximum 60 queues per bus per service date
- Queue numbers are assigned sequentially and never reused
- Passwords are stored securely (hashed)
- All complaints and reports are stored securely

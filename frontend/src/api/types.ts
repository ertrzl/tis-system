// Backend DTO-ları ilə eyni: Tis.Application/DTOs/*

export type UserRole = "SuperAdmin" | "Admin" | "Teacher" | "Student";

export interface CurrentUser {
  id: number;
  email: string;
  studentNumber: string | null;
  firstName: string;
  lastName: string;
  role: UserRole;
  tenantId: number;
  tenantName: string;
}

export interface LoginRequest {
  tenantCode: string;
  identifier: string; // tələbə nömrəsi və ya e-poçt
  password: string;
}

export interface TokenResponse {
  accessToken: string;
  expiresAt: string;
  refreshToken: string;
  refreshExpiresAt: string;
  user: CurrentUser;
}

// ---- Universitetlər (SuperAdmin) ----

export interface Tenant {
  id: number;
  code: string;
  name: string;
  isActive: boolean;
  isPlatform: boolean;
  userCount: number;
  createdAt: string;
  // Yalnız yaradılma / yenidən göndərmə cavabında: ilk adminə dəvət e-poçtu göndərilibmi
  inviteEmailSent: boolean | null;
  // Dəvət bağlantısı: yalnız inkişaf (Development) rejimində gəlir
  inviteLink: string | null;
}

export interface CreateTenantRequest {
  code: string;
  name: string;
  adminEmail: string;
  adminFirstName: string;
  adminLastName: string;
}

// ---- İstifadəçilər (Admin) ----

export interface UserItem {
  id: number;
  email: string;
  studentNumber: string | null;
  firstName: string;
  lastName: string;
  role: UserRole;
  isActive: boolean;
  groupId: number | null;
  groupName: string | null;
  invitationPending: boolean;
  createdAt: string;
  // Yalnız yaratma / dəvəti yenidən göndərmə cavabında
  inviteEmailSent: boolean | null;
  inviteLink: string | null;
}

export type NewUserRole = "Student" | "Teacher" | "Admin";

export interface CreateUserRequest {
  role: NewUserRole;
  studentNumber: string;
  groupId: number | null;
  firstName: string;
  lastName: string;
  email: string;
}

export interface ImportRowResult {
  row: number;
  email: string;
  success: boolean;
  error: string | null;
  inviteLink: string | null;
}

export interface ImportUsersResult {
  total: number;
  created: number;
  failed: number;
  rows: ImportRowResult[];
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasMore: boolean;
}

// ---- Akademik struktur (Admin) ----
// Fakültə → (Kafedralar) və (İxtisaslar → Qruplar). Kafedra müəllim/fənlər, ixtisas isə tələbə qrupları üçündür.

export type DegreeLevel = "Bachelor" | "Master" | "Doctorate";

export interface GroupNode {
  id: number;
  name: string;
  admissionYear: number;
  studentCount: number;
}

export interface ProgramNode {
  id: number;
  name: string;
  code: string | null;
  degree: DegreeLevel;
  durationYears: number;
  groups: GroupNode[];
}

export interface DepartmentNode {
  id: number;
  name: string;
}

export interface FacultyNode {
  id: number;
  name: string;
  departments: DepartmentNode[];
  programs: ProgramNode[];
}

// ---- Dəvət ----

export interface InviteInfo {
  firstName: string;
  email: string;
  studentNumber: string | null;
  tenantName: string;
}

export type JobStatus = 'created' | 'assigned' | 'started' | 'completed' | 'failed';
export type JobPriority = 'low' | 'normal' | 'high';

export interface JobDto {
  id: number;
  title: string;
  description: string;
  siteId: number;
  siteAddress: string;
  siteLatitude: number;
  siteLongitude: number;
  customerId: number;
  customerName: string;
  customerPhone: string;
  jobTypeId: number;
  jobTypeName: string;
  jobDate: string;
  windowStart: string;
  windowEnd: string;
  priority: JobPriority;
  assignedTo: number | null;
  assignedToName: string | null;
  status: JobStatus;
  version: number;
  createdBy: number;
  startedAt: string | null;
  completedAt: string | null;
  followUpOf: number | null;
  reportOutcome: 'completed' | 'failed' | null;
  isOverdue: boolean;
  isAtRisk: boolean;
}

export interface ChecklistItemDto {
  id: number;
  label: string;
  sortOrder: number;
  isRequired: boolean;
}

export interface JobSaveResponse {
  job: JobDto;
  warnings: string[];
}

export interface JobTypeDto {
  id: number;
  name: string;
  isActive: boolean;
}

export interface TechnicianDto {
  id: number;
  name: string;
  isActive: boolean;
}

export interface CreateJobRequest {
  title: string;
  description: string;
  siteId: number;
  jobTypeId: number;
  jobDate: string;
  windowStart: string;
  windowEnd: string;
  priority: JobPriority;
  assignedTo: number | null;
}

export interface UpdateJobRequest {
  version: number;
  title: string;
  description: string;
  jobTypeId: number;
  jobDate: string;
  windowStart: string;
  windowEnd: string;
  priority: JobPriority;
}

export interface AssignJobRequest {
  version: number;
  technicianId: number;
  jobDate?: string;
}

export interface FailJobRequest {
  reason: string;
}

export interface HistoryEntryDto {
  id: number;
  jobId: number;
  oldStatus: JobStatus | null;
  newStatus: JobStatus;
  changedBy: number;
  changedByName: string;
  assignedTo: number | null;
  assignedToName: string | null;
  reason: string | null;
  oldJobDate: string | null;
  newJobDate: string | null;
  changeNote: string | null;
  arrivalDistanceM: number | null;
  arrivalAccuracyM: number | null;
  arrivalFlagged: boolean;
  clientActionAt: string;
  receivedAt: string;
  clockFlagged: boolean;
}

export interface ReportChecklistDto {
  checklistItemId: number;
  label: string;
  isRequired: boolean;
  isChecked: boolean;
}

export interface ReportPhotoDto {
  id: number;
  caption: string | null;
  takenAt: string;
  fileHash: string;
}

export interface ReportDto {
  id: number;
  jobId: number;
  outcome: 'completed' | 'failed';
  notes: string;
  submittedAt: string;
  submittedBy: number;
  submittedByName: string;
  hasSignature: boolean;
  signatureHash: string | null;
  reportHash: string;
  checklist: ReportChecklistDto[];
  photos: ReportPhotoDto[];
}

export interface ReportVerificationDto {
  isValid: boolean;
  storedHash: string;
  computedHash: string;
  checkedAt: string;
  problems: string[];
}

export interface ApiErrorResponse {
  status: number;
  code: string;
  message: string;
  fieldErrors: { field: string; message: string }[];
  correlationId: string;
  details?: unknown;
}

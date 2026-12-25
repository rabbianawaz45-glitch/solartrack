import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { AuthService } from '../../../core/auth/auth.service';
import { UserRole } from '../../../core/auth/auth.models';
import { ApiErrorResponse, OpenJobRef, UserAdminDto } from '../models/staff.models';
import { StaffApi } from '../services/staff.api';

@Component({
  selector: 'app-staff-page',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatSnackBarModule
  ],
  templateUrl: './staff-page.html',
  styleUrl: './staff-page.scss'
})
export class StaffPage implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly api = inject(StaffApi);
  private readonly auth = inject(AuthService);
  private readonly snackBar = inject(MatSnackBar);

  readonly staff = signal<UserAdminDto[]>([]);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  readonly editorOpen = signal(false);
  readonly resetOpen = signal(false);
  readonly editingId = signal<number | null>(null);
  readonly saving = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly blockingJobs = signal<OpenJobRef[]>([]);

  readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(255)]],
    password: ['', [Validators.required, Validators.minLength(8), Validators.maxLength(200), Validators.pattern(/^(?=.*[A-Za-z])(?=.*\d).+$/)]],
    role: ['field_staff' as UserRole, [Validators.required]]
  });

  readonly resetForm = this.fb.nonNullable.group({
    newPassword: ['', [Validators.required, Validators.minLength(8), Validators.maxLength(200), Validators.pattern(/^(?=.*[A-Za-z])(?=.*\d).+$/)]]
  });

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.api.list().subscribe({
      next: (users) => {
        this.staff.set(users);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.loading.set(false);
        this.loadError.set(this.apiError(error)?.message ?? 'Could not load staff.');
      }
    });
  }

  newUser(): void {
    this.editingId.set(null);
    this.errorMessage.set(null);
    this.blockingJobs.set([]);
    this.form.reset({ name: '', email: '', password: '', role: 'field_staff' });
    this.form.controls.password.setValidators([
      Validators.required,
      Validators.minLength(8),
      Validators.maxLength(200),
      Validators.pattern(/^(?=.*[A-Za-z])(?=.*\d).+$/)
    ]);
    this.form.controls.password.updateValueAndValidity();
    this.editorOpen.set(true);
    this.resetOpen.set(false);
  }

  editUser(user: UserAdminDto): void {
    this.editingId.set(user.id);
    this.errorMessage.set(null);
    this.blockingJobs.set([]);
    this.form.reset({ name: user.name, email: user.email, password: '', role: user.role });
    this.form.controls.password.clearValidators();
    this.form.controls.password.updateValueAndValidity();
    this.editorOpen.set(true);
    this.resetOpen.set(false);
  }

  saveUser(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.saving.set(true);
    this.errorMessage.set(null);
    const id = this.editingId();
    const values = this.form.getRawValue();
    const request = id === null
      ? this.api.create({ name: values.name, email: values.email, password: values.password, role: values.role })
      : this.api.update(id, { name: values.name, email: values.email, role: values.role });

    request.subscribe({
      next: () => {
        this.saving.set(false);
        this.editorOpen.set(false);
        this.snackBar.open(id === null ? 'User created.' : 'User updated.', 'Close', { duration: 3000 });
        this.load();
      },
      error: (error: HttpErrorResponse) => this.handleError(error)
    });
  }

  setUserActive(user: UserAdminDto, isActive: boolean): void {
    const action = isActive ? 'Activate' : 'Deactivate';
    if (!window.confirm(`${action} ${user.name}?`)) return;
    this.blockingJobs.set([]);
    this.api.setActive(user.id, { isActive }).subscribe({
      next: () => {
        this.snackBar.open(isActive ? 'User activated.' : 'User deactivated.', 'Close', { duration: 3000 });
        this.load();
      },
      error: (error: HttpErrorResponse) => this.handleError(error)
    });
  }

  openPasswordReset(user: UserAdminDto): void {
    this.editingId.set(user.id);
    this.errorMessage.set(null);
    this.resetForm.reset({ newPassword: '' });
    this.resetOpen.set(true);
    this.editorOpen.set(false);
  }

  savePasswordReset(): void {
    if (this.resetForm.invalid) {
      this.resetForm.markAllAsTouched();
      return;
    }
    const id = this.editingId();
    if (id === null) return;
    this.saving.set(true);
    this.api.resetPassword(id, this.resetForm.getRawValue()).subscribe({
      next: () => {
        this.saving.set(false);
        this.resetOpen.set(false);
        this.snackBar.open('Password reset. Existing tokens are invalidated.', 'Close', { duration: 4000 });
      },
      error: (error: HttpErrorResponse) => this.handleError(error)
    });
  }

  isCurrentUser(user: UserAdminDto): boolean {
    return this.auth.user()?.id === user.id;
  }

  private handleError(error: HttpErrorResponse): void {
    this.saving.set(false);
    const body = this.apiError(error);
    this.errorMessage.set(body?.message ?? 'The request failed.');
    const details = body?.details;
    if (Array.isArray(details)) this.blockingJobs.set(details as OpenJobRef[]);
    for (const field of body?.fieldErrors ?? []) {
      const control = this.form.get(field.field) ?? this.resetForm.get(field.field);
      control?.setErrors({ server: field.message });
    }
  }

  private apiError(error: HttpErrorResponse): ApiErrorResponse | undefined {
    return error.error as ApiErrorResponse | undefined;
  }
}

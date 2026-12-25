import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { ApiErrorResponse, CustomerDto, SiteDto } from '../models/catalog.models';
import { CustomersSitesApi } from '../services/customers-sites.api';
import { Coordinates, SiteMapPicker } from '../components/site-map-picker/site-map-picker';

@Component({
  selector: 'app-customers-sites-page',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatSnackBarModule,
    SiteMapPicker
  ],
  templateUrl: './customers-sites-page.html',
  styleUrl: './customers-sites-page.scss'
})
export class CustomersSitesPage implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly api = inject(CustomersSitesApi);
  private readonly snackBar = inject(MatSnackBar);

  readonly customers = signal<CustomerDto[]>([]);
  readonly sites = signal<SiteDto[]>([]);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  readonly saving = signal(false);
  readonly customerEditorOpen = signal(false);
  readonly siteEditorOpen = signal(false);
  readonly customerEditId = signal<number | null>(null);
  readonly siteEditId = signal<number | null>(null);
  readonly formError = signal<string | null>(null);

  readonly customerForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(150)]],
    phone: ['', [Validators.required, Validators.maxLength(30), Validators.pattern(/^[0-9+\-()\s]{6,30}$/)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(255)]]
  });

  readonly siteForm = this.fb.nonNullable.group({
    customerId: [0, [Validators.required, Validators.min(1)]],
    address: ['', [Validators.required, Validators.maxLength(300)]],
    latitude: this.fb.control<number | null>(null, [Validators.required, Validators.min(-90), Validators.max(90)]),
    longitude: this.fb.control<number | null>(null, [Validators.required, Validators.min(-180), Validators.max(180)])
  });

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadError.set(null);
    this.api.getCustomers().subscribe({
      next: (customers) => {
        this.customers.set(customers);
        this.api.getSites().subscribe({
          next: (sites) => {
            this.sites.set(sites);
            this.loading.set(false);
          },
          error: (error: HttpErrorResponse) => this.failLoad(error)
        });
      },
      error: (error: HttpErrorResponse) => this.failLoad(error)
    });
  }

  newCustomer(): void {
    this.customerEditId.set(null);
    this.formError.set(null);
    this.customerForm.reset({ name: '', phone: '', email: '' });
    this.customerEditorOpen.set(true);
  }

  editCustomer(customer: CustomerDto): void {
    this.customerEditId.set(customer.id);
    this.formError.set(null);
    this.customerForm.reset({ name: customer.name, phone: customer.phone, email: customer.email });
    this.customerEditorOpen.set(true);
  }

  saveCustomer(): void {
    if (this.customerForm.invalid) {
      this.customerForm.markAllAsTouched();
      return;
    }
    this.saving.set(true);
    this.formError.set(null);
    const id = this.customerEditId();
    const request = this.customerForm.getRawValue();
    const save = id === null ? this.api.createCustomer(request) : this.api.updateCustomer(id, request);
    save.subscribe({
      next: () => {
        this.saving.set(false);
        this.customerEditorOpen.set(false);
        this.snackBar.open('Customer saved.', 'Close', { duration: 3000 });
        this.load();
      },
      error: (error: HttpErrorResponse) => this.handleFormError(error, this.customerForm)
    });
  }

  deleteCustomer(customer: CustomerDto): void {
    if (!window.confirm(`Delete customer "${customer.name}"?`)) return;
    this.api.deleteCustomer(customer.id).subscribe({
      next: () => {
        this.snackBar.open('Customer deleted.', 'Close', { duration: 3000 });
        this.load();
      },
      error: (error: HttpErrorResponse) => this.showApiError(error)
    });
  }

  newSite(): void {
    this.siteEditId.set(null);
    this.formError.set(null);
    this.siteForm.reset({
      customerId: this.customers()[0]?.id ?? 0,
      address: '',
      latitude: null,
      longitude: null
    });
    this.siteEditorOpen.set(true);
  }

  editSite(site: SiteDto): void {
    this.siteEditId.set(site.id);
    this.formError.set(null);
    this.siteForm.reset({
      customerId: site.customerId,
      address: site.address,
      latitude: site.latitude,
      longitude: site.longitude
    });
    this.siteEditorOpen.set(true);
  }

  selectCoordinates(coordinates: Coordinates): void {
    this.siteForm.patchValue(coordinates);
  }

  saveSite(): void {
    if (this.siteForm.invalid) {
      this.siteForm.markAllAsTouched();
      return;
    }
    this.saving.set(true);
    this.formError.set(null);
    const id = this.siteEditId();
    const values = this.siteForm.getRawValue();
    if (values.latitude === null || values.longitude === null) return;
    const request = { ...values, latitude: values.latitude, longitude: values.longitude };
    const save = id === null ? this.api.createSite(request) : this.api.updateSite(id, request);
    save.subscribe({
      next: () => {
        this.saving.set(false);
        this.siteEditorOpen.set(false);
        this.snackBar.open('Site saved.', 'Close', { duration: 3000 });
        this.load();
      },
      error: (error: HttpErrorResponse) => this.handleFormError(error, this.siteForm)
    });
  }

  deleteSite(site: SiteDto): void {
    if (!window.confirm(`Delete site "${site.address}"?`)) return;
    this.api.deleteSite(site.id).subscribe({
      next: () => {
        this.snackBar.open('Site deleted.', 'Close', { duration: 3000 });
        this.load();
      },
      error: (error: HttpErrorResponse) => this.showApiError(error)
    });
  }

  customerName(customerId: number): string {
    return this.customers().find((customer) => customer.id === customerId)?.name ?? '';
  }

  private handleFormError(
    error: HttpErrorResponse,
    form: FormGroup
  ): void {
    this.saving.set(false);
    const body = error.error as ApiErrorResponse | undefined;
    for (const field of body?.fieldErrors ?? []) {
      const control = form.get(field.field);
      control?.setErrors({ server: field.message });
    }
    this.formError.set(body?.message ?? 'Could not save this record.');
    if (body?.fieldErrors.length) {
      this.formError.set(body.fieldErrors.map((field) => field.message).join(' '));
    }
    if (error.status === 409) this.formError.set(body?.message ?? 'This record cannot be changed.');
  }

  private showApiError(error: HttpErrorResponse): void {
    const body = error.error as ApiErrorResponse | undefined;
    this.snackBar.open(body?.message ?? 'The request failed.', 'Close', { duration: 6000 });
  }

  private failLoad(error: HttpErrorResponse): void {
    this.loading.set(false);
    const body = error.error as ApiErrorResponse | undefined;
    this.loadError.set(body?.message ?? 'Could not load customers and sites.');
  }
}

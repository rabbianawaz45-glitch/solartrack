import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router } from '@angular/router';
import { MatSnackBar } from '@angular/material/snack-bar';
import { CustomersSitesApi } from '../../customers-sites/services/customers-sites.api';
import { JobSaveResponse } from '../models/job.models';
import { JobsApi } from '../services/jobs.api';
import { JobEditorPage } from './job-editor-page';

describe('JobEditorPage save message', () => {
  let snackBar: jasmine.SpyObj<MatSnackBar>;
  let save: (warnings: string[]) => void;

  beforeEach(() => {
    snackBar = jasmine.createSpyObj<MatSnackBar>('MatSnackBar', ['open']);
    TestBed.configureTestingModule({
      providers: [
        { provide: JobsApi, useValue: {} },
        { provide: CustomersSitesApi, useValue: {} },
        { provide: ActivatedRoute, useValue: {} },
        { provide: Router, useValue: { navigate: () => Promise.resolve(true) } },
        { provide: MatSnackBar, useValue: snackBar }
      ]
    });
    const page = TestBed.runInInjectionContext(() => new JobEditorPage());
    save = (warnings) =>
      page['saved']({ job: { id: 1 }, warnings } as unknown as JobSaveResponse, 'Job saved.');
  });

  it('keeps an overlap warning open until it is closed', () => {
    save(['Technician A has an overlapping job.']);

    expect(snackBar.open).toHaveBeenCalledOnceWith(
      'Job saved. Warning: Technician A has an overlapping job.', 'Close');
  });

  it('closes the normal success message by itself', () => {
    save([]);

    expect(snackBar.open).toHaveBeenCalledOnceWith('Job saved.', 'Close', { duration: 3000 });
  });
});

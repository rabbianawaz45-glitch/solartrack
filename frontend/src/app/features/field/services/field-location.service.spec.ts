import { TestBed } from '@angular/core/testing';
import { DutyApi } from './duty.api';
import { FieldLocationService } from './field-location.service';

describe('FieldLocationService', () => {
  it('does not request a position while off duty', async () => {
    const dutyApi = jasmine.createSpyObj<DutyApi>('DutyApi', ['ping']);
    TestBed.configureTestingModule({ providers: [{ provide: DutyApi, useValue: dutyApi }] });
    const location = TestBed.inject(FieldLocationService);
    const getCurrentPosition = spyOn(navigator.geolocation, 'getCurrentPosition');

    expect(await location.capture()).toBeNull();
    expect(getCurrentPosition).not.toHaveBeenCalled();
    expect(dutyApi.ping).not.toHaveBeenCalled();
  });
});

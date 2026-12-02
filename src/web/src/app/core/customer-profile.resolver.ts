import { inject } from '@angular/core';
import { RedirectCommand, ResolveFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { CustomerAuthService } from './customer-auth.service';
import { CustomerProfile } from './models/customer-profile.model';

export const loadCustomerProfile: ResolveFn<CustomerProfile> = (_, state) => {
  const login = inject(Router).createUrlTree(['/account/login'], { queryParams: { returnTo: state.url } });
  return inject(CustomerAuthService).profile().pipe(
    map((profile) => profile.email ? profile : new RedirectCommand(login)),
  );
};

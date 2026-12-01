import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { AuthService, ConfigStateService, LocalizationPipe } from '@abp/ng.core';

@Component({
  selector: 'app-home',
  templateUrl: './home.component.html',
  imports: [LocalizationPipe, RouterLink]
})
export class HomeComponent {
  private readonly authService = inject(AuthService);
  protected readonly currentUser = toSignal(inject(ConfigStateService).getOne$('currentUser'));

  login() {
    this.authService.navigateToLogin();
  }
}

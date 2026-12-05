import { Pipe, PipeTransform } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, RouterLink } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { AuthService, ConfigStateService } from '@abp/ng.core';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { HomeComponent } from './home.component';

@Pipe({ name: 'abpLocalization' })
class TestLocalizationPipe implements PipeTransform {
  transform(key: string): string { return key; }
}

describe('HomeComponent', () => {
  const auth = { navigateToLogin: vi.fn() };
  const currentUser = new BehaviorSubject({ isAuthenticated: false });

  beforeEach(() => {
    currentUser.next({ isAuthenticated: false });
    auth.navigateToLogin.mockClear();
    TestBed.configureTestingModule({
      imports: [HomeComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: auth },
        { provide: ConfigStateService, useValue: { getOne$: () => currentUser.asObservable() } },
      ],
    });
    TestBed.overrideComponent(HomeComponent, { set: { imports: [TestLocalizationPipe, RouterLink] } });
  });

  it('permite iniciar sesión desde la portada pública', () => {
    const fixture = TestBed.createComponent(HomeComponent);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('a')).toBeNull();
    fixture.nativeElement.querySelector('button').click();
    expect(auth.navigateToLogin).toHaveBeenCalledOnce();
  });

  it('abre la despensa y el catálogo para quien inició sesión', () => {
    const fixture = TestBed.createComponent(HomeComponent);
    fixture.detectChanges();
    currentUser.next({ isAuthenticated: true });
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('button')).toBeNull();
    const links = [...fixture.nativeElement.querySelectorAll('a')].map(link => link.getAttribute('href'));
    expect(links).toEqual(['/pantry', '/catalog']);
  });
});

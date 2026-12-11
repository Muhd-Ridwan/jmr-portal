import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  LucideBanknote,
  LucideCircleAlert,
  LucideCircleCheck,
  LucideDynamicIcon,
  LucideFileText,
  LucideUsers,
} from '@lucide/angular';

@Component({
  selector: 'app-home-dashboard',
  imports: [RouterLink, LucideDynamicIcon],
  templateUrl: './dashboard.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Dashboard {
  protected readonly parentName = signal('Parent');

  protected readonly childList = [
    { name: 'Aisha', service: 'Quran reading', paid: true, message: 'Paid up to October 2026' },
    {
      name: 'Hamzah',
      service: 'Tuition and Quran reading',
      paid: false,
      message: 'September and October are not paid',
    },
  ];

  protected readonly iconPaid = LucideCircleCheck;
  protected readonly iconDue = LucideCircleAlert;

  protected readonly tasks = [
    {
      label: 'Payment history',
      hint: 'See every payment you have made',
      icon: LucideBanknote,
      route: '/home/my/payments',
    },
    {
      label: 'My children',
      hint: 'See your children and their classes',
      icon: LucideUsers,
      route: '/home/my/children',
    },
    {
      label: 'My report',
      hint: 'See a summary of your payments',
      icon: LucideFileText,
      route: '/home/my/reports',
    },
  ];
}

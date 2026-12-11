import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  LucideBanknote,
  LucideCircleAlert,
  LucideDynamicIcon,
  LucideSearch,
  LucideUserPlus,
} from '@lucide/angular';

@Component({
  selector: 'app-dashboard',
  imports: [RouterLink, CurrencyPipe, DatePipe, LucideDynamicIcon],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Dashboard {
  protected readonly adminName = signal('Admin');
  protected readonly today = new Date();

  protected readonly tasks = [
    {
      label: 'Register new parent',
      hint: 'Add a parent and their children',
      icon: LucideUserPlus,
      route: '/admin/parents/new',
    },
    {
      label: 'Record a payment',
      hint: 'Take a monthly or registration fee',
      icon: LucideBanknote,
      route: '/admin/payments/new',
    },
    {
      label: 'Find a parent or child',
      hint: 'Search by name or phone number',
      icon: LucideSearch,
      route: '/admin/search',
    },
    {
      label: 'Who has not paid',
      hint: 'See overdue parents this month',
      icon: LucideCircleAlert,
      route: '/admin/overdue',
    },
  ];

  /**
   * Placeholder numbers. These will come from the API
   */
  protected readonly activeChildren = signal(34);
  protected readonly collectedThisMonth = signal(1200);
  protected readonly overdueCount = signal(5);
}

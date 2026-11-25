export type SidebarIcon = 'grid' | 'journal' | 'calendar' | 'building-add' | 'door-open' | 'star';

export interface NavItem {
  label: string;
  route: string;
  icon: SidebarIcon;
  exact?: boolean;
  roles?: string[];
}
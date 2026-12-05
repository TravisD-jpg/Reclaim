import { Badge, Button, Group, Menu } from '@mantine/core'
import { notifications } from '@mantine/notifications'
import { IconChevronDown, IconLogout, IconUserCircle } from '@tabler/icons-react'
import { useAuth } from './authContext'

const roleLabels = { dev: 'Developer', staff: 'Staff', user: 'Student' }

export function UserMenu() {
  const { account, isStaff, logout } = useAuth()

  async function handleLogout() {
    try {
      await logout()
    } catch (error) {
      notifications.show({ color: 'red', title: 'Could not log out', message: error.message })
    }
  }

  return (
    <Group gap="xs" wrap="nowrap">
      <Badge color={isStaff ? 'akronGold' : 'gray'} variant="filled" visibleFrom="sm">
        {roleLabels[account.role]}
      </Badge>
      <Menu position="bottom-end" width={220}>
        <Menu.Target>
          <Button variant="subtle" color="gray.0" leftSection={<IconUserCircle size={18} />}
            rightSection={<IconChevronDown size={14} />}>
            {account.name}
          </Button>
        </Menu.Target>
        <Menu.Dropdown>
          <Menu.Label>{account.email}</Menu.Label>
          <Menu.Item leftSection={<IconLogout size={16} />} onClick={handleLogout}>Log out</Menu.Item>
        </Menu.Dropdown>
      </Menu>
    </Group>
  )
}

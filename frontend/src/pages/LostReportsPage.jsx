import { useEffect, useState } from 'react'
import { Button, Center, Loader, Paper, Stack, Table, Text } from '@mantine/core'
import { notifications } from '@mantine/notifications'
import { IconMoodEmpty, IconPlus } from '@tabler/icons-react'
import { Link, useNavigate } from 'react-router'
import { api } from '../api'
import { useAuth } from '../auth/authContext'
import { StatusBadge } from '../components/StatusBadge'
import { formatDate } from '../format'
import { PageHeader } from '../layout/PageHeader'

// The API returns every report to staff and only their own to everyone else.
export function LostReportsPage() {
  const { isStaff } = useAuth()
  const navigate = useNavigate()
  const [reports, setReports] = useState(null)

  useEffect(() => {
    let ignore = false // Drop a response that arrives after the page unmounts.
    api.get('/lost-reports')
      .then((result) => !ignore && setReports(result))
      .catch((error) => notifications.show({ color: 'red', title: 'Could not load reports', message: error.message }))
    return () => { ignore = true }
  }, [])

  return (
    <>
      <PageHeader
        title="Lost Reports"
        description={isStaff ? 'Items people have reported missing.' : 'Items you have reported missing.'}
      >
        <Button component={Link} to="/lost-reports/new" leftSection={<IconPlus size={16} />}>Report lost item</Button>
      </PageHeader>

      <Paper withBorder>
        {reports === null ? (
          <Center p="xl"><Loader /></Center>
        ) : reports.length === 0 ? (
          <Stack align="center" gap="xs" p="xl" c="dimmed">
            <IconMoodEmpty size={32} />
            <Text>No lost reports yet.</Text>
          </Stack>
        ) : (
          <Table.ScrollContainer minWidth={700}>
            <Table striped verticalSpacing="sm" horizontalSpacing="md">
              <Table.Thead>
                <Table.Tr>
                  <Table.Th>Item</Table.Th>
                  <Table.Th>Category</Table.Th>
                  <Table.Th>Last seen</Table.Th>
                  <Table.Th>Date lost</Table.Th>
                  {isStaff && <Table.Th>Reported by</Table.Th>}
                  <Table.Th>Status</Table.Th>
                </Table.Tr>
              </Table.Thead>
              <Table.Tbody>
                {reports.map((report) => (
                  <Table.Tr key={report.reportId} onClick={() => navigate(`/lost-reports/${report.reportId}`)} style={{ cursor: 'pointer' }}>
                    <Table.Td>
                      <Text fw={500} size="sm">{report.name}</Text>
                      {report.description && <Text c="dimmed" size="xs" lineClamp={1}>{report.description}</Text>}
                    </Table.Td>
                    <Table.Td>{report.categoryName ?? '—'}</Table.Td>
                    <Table.Td>{report.building ?? '—'}</Table.Td>
                    <Table.Td>{formatDate(report.dateLost)}</Table.Td>
                    {isStaff && <Table.Td>{report.reporterName}</Table.Td>}
                    <Table.Td><StatusBadge status={report.status} /></Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          </Table.ScrollContainer>
        )}
      </Paper>
    </>
  )
}

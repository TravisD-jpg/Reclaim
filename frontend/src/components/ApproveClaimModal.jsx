import { useEffect, useState } from 'react'
import { Button, Group, Modal, Select, Stack, Text } from '@mantine/core'
import { notifications } from '@mantine/notifications'
import { api } from '../api'
import { formatDate } from '../format'

// Staff hand an item to its owner. The API records the signed-in staff member as the approver.
export function ApproveClaimModal({ item, opened, onClose, onApproved }) {
  const [users, setUsers] = useState([])
  const [reports, setReports] = useState([])
  const [userId, setUserId] = useState(null)
  const [reportId, setReportId] = useState(null)
  const [saving, setSaving] = useState(false)

  useEffect(() => {
    if (!opened) return
    api.get('/users')
      .then(setUsers)
      .catch((error) => notifications.show({ color: 'red', title: 'Could not load accounts', message: error.message }))
  }, [opened])

  // Only the claimant's open reports can be linked to the claim.
  function chooseClaimant(value) {
    setUserId(value)
    setReportId(null)
    setReports([])
    if (!value) return
    api.get(`/lost-reports?userId=${value}&status=open`)
      .then(setReports)
      .catch((error) => notifications.show({ color: 'red', title: 'Could not load reports', message: error.message }))
  }

  function close() {
    chooseClaimant(null)
    onClose()
  }

  async function approve() {
    setSaving(true)
    try {
      await api.post('/claims', { itemId: item.itemId, userId: Number(userId), reportId: reportId && Number(reportId) })
      notifications.show({ color: 'teal', message: `${item.name} claimed.` })
      close()
      onApproved()
    } catch (error) {
      notifications.show({ color: 'red', title: 'Could not approve claim', message: error.message })
    } finally {
      setSaving(false)
    }
  }

  const userOptions = users.map((user) => ({ value: String(user.userId), label: `${user.name} (${user.email})` }))
  const reportOptions = reports.map((report) => ({
    value: String(report.reportId),
    label: report.dateLost ? `${report.name}, lost ${formatDate(report.dateLost)}` : report.name,
  }))

  return (
    <Modal opened={opened} onClose={close} title={`Approve claim: ${item.name}`} centered>
      <Stack>
        <Text size="sm" c="dimmed">Only approve after checking the claimant's UA ID and confirming the item is theirs.</Text>
        <Select label="Claimant" placeholder="Search by name or email" data={userOptions} value={userId}
          onChange={chooseClaimant} searchable withAsterisk />
        <Select label="Lost report" placeholder={userId && reports.length === 0 ? 'No open reports' : 'None (walk-in)'}
          data={reportOptions} value={reportId} onChange={setReportId} disabled={reports.length === 0} clearable />
      </Stack>
      <Group justify="flex-end" mt="lg">
        <Button variant="default" onClick={close}>Cancel</Button>
        <Button color="teal" loading={saving} disabled={!userId} onClick={approve}>Approve claim</Button>
      </Group>
    </Modal>
  )
}

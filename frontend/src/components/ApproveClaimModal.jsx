import { useEffect, useState } from 'react'
import { Alert, Button, Group, Modal, Select, Stack, Text, Textarea } from '@mantine/core'
import { notifications } from '@mantine/notifications'
import { IconAlertTriangle, IconCircleCheck, IconLock } from '@tabler/icons-react'
import { api } from '../api'
import { formatDate, formatDateTime } from '../format'

// Staff hand an item to its owner. If the item has hidden details, the claimant must first describe them
// (Identity Verification). The API records the signed-in staff member as the approver.
export function ApproveClaimModal({ item, opened, onClose, onApproved }) {
  const [users, setUsers] = useState([])
  const [reports, setReports] = useState([])
  const [userId, setUserId] = useState(null)
  const [reportId, setReportId] = useState(null)
  const [verification, setVerification] = useState(null)
  const [answer, setAnswer] = useState('')
  const [checking, setChecking] = useState(false)
  const [saving, setSaving] = useState(false)

  useEffect(() => {
    if (!opened) return
    api.get('/users')
      .then(setUsers)
      .catch((error) => notifications.show({ color: 'red', title: 'Could not load accounts', message: error.message }))
  }, [opened])

  // Loads the claimant's open reports (the only ones a claim can link) and where they stand on verification.
  function chooseClaimant(value) {
    setUserId(value)
    setReportId(null)
    setReports([])
    setVerification(null)
    setAnswer('')
    if (!value) return
    api.get(`/lost-reports?userId=${value}&status=open`)
      .then(setReports)
      .catch((error) => notifications.show({ color: 'red', title: 'Could not load reports', message: error.message }))
    api.get(`/items/${item.itemId}/verification?userId=${value}`)
      .then(setVerification)
      .catch((error) => notifications.show({ color: 'red', title: 'Could not load verification', message: error.message }))
  }

  function close() {
    chooseClaimant(null)
    onClose()
  }

  async function checkAnswer() {
    setChecking(true)
    try {
      const result = await api.post(`/items/${item.itemId}/verification`, { userId: Number(userId), answer: answer.trim() })
      setVerification(result)
      setAnswer('')
      if (!result.passed && !result.lockedUntil) {
        const left = result.maxFailedAttempts - result.recentFailures
        notifications.show({ color: 'orange', message: `That didn't match. ${left} attempt${left === 1 ? '' : 's'} left.` })
      }
    } catch (error) {
      notifications.show({ color: 'red', title: 'Could not check answer', message: error.message })
    } finally {
      setChecking(false)
    }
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
  const needsVerification = verification !== null && verification.detailCount > 0
  const canApprove = verification !== null && (!needsVerification || verification.passed)

  return (
    <Modal opened={opened} onClose={close} title={`Approve claim: ${item.name}`} centered size="lg">
      <Stack>
        <Text size="sm" c="dimmed">Check the claimant's UA ID before handing the item over.</Text>
        <Select label="Claimant" placeholder="Search by name or email" data={userOptions} value={userId}
          onChange={chooseClaimant} searchable withAsterisk />
        <Select label="Lost report" placeholder={userId && reports.length === 0 ? 'No open reports' : 'None (walk-in)'}
          data={reportOptions} value={reportId} onChange={setReportId} disabled={reports.length === 0} clearable />
        {verification && <VerificationStep verification={verification} answer={answer} onAnswerChange={setAnswer}
          checking={checking} onCheck={checkAnswer} />}
      </Stack>
      <Group justify="flex-end" mt="lg">
        <Button variant="default" onClick={close}>Cancel</Button>
        <Button color="teal" loading={saving} disabled={!canApprove} onClick={approve}>Approve claim</Button>
      </Group>
    </Modal>
  )
}

// Staff ask the claimant what makes the item theirs and type in the answer. The hidden details stay hidden here,
// so staff can't lead the claimant.
function VerificationStep({ verification, answer, onAnswerChange, checking, onCheck }) {
  if (verification.detailCount === 0) {
    return (
      <Alert color="gray" icon={<IconAlertTriangle size={18} />} title="No hidden details on file">
        This item can't be verified with questions. Confirm ownership another way, such as a photo or a description of the contents.
      </Alert>
    )
  }
  if (verification.passed) {
    return (
      <Alert color="teal" icon={<IconCircleCheck size={18} />} title="Identity verified">
        The claimant described this item's hidden details.
      </Alert>
    )
  }
  if (verification.lockedUntil) {
    return (
      <Alert color="red" icon={<IconLock size={18} />} title="Locked out">
        {verification.recentFailures} failed attempts. This claimant can try again after {formatDateTime(verification.lockedUntil)}.
      </Alert>
    )
  }
  return (
    <Stack gap="xs">
      <Textarea label="Identity check" autosize minRows={2} maxLength={300} value={answer}
        onChange={(event) => onAnswerChange(event.currentTarget.value)}
        description={`Ask what makes the item theirs that isn't in the public description. This item has ${verification.detailCount} hidden detail${verification.detailCount === 1 ? '' : 's'}.`}
        placeholder="Type what the claimant says, e.g. a keychain, initials, or what's inside" />
      <Group justify="space-between">
        <Text size="xs" c={verification.recentFailures > 0 ? 'red' : 'dimmed'}>
          {verification.recentFailures} of {verification.maxFailedAttempts} attempts used
        </Text>
        <Button size="xs" variant="light" loading={checking} disabled={!answer.trim()} onClick={onCheck}>Check answer</Button>
      </Group>
    </Stack>
  )
}

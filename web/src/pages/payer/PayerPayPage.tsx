import { useSearchParams } from 'react-router'
import { usePayerHousehold, usePayerPay } from '../../api/payer'
import { TestPaymentMark } from '../../components/member/parts'
import { Loaded, Page } from '../../components/ui'
import { PayContent } from '../member/PayPage'
import { useHouseholdId } from './parts'

/** /payer/h/:householdId/pay: PRODUCT.md M-12.3. The household's way is used and never chosen here; holds go on the payer's card within its limit. */
export default function PayerPayPage() {
  const id = useHouseholdId()
  const [params] = useSearchParams()
  const pay = usePayerPay(id, params.get('checkout'))
  const name = usePayerHousehold(id).data?.name ?? 'the home'
  return (
    <Page title={`Pay for ${name}`} narrow back={{ to: `/payer/h/${id}`, label: name }}>
      <TestPaymentMark />
      <Loaded query={pay}>{(data) => <PayContent page={data} payer={{ householdId: id, name }} />}</Loaded>
    </Page>
  )
}

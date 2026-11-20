const C=require('./common.cjs');
const S=require(C.path.resolve(C.root,'../SEP490_GFA26SE027_FA26SE021_FE_WEB/node_modules/@microsoft/signalr'));
const Ws=require(C.path.resolve(C.root,'../SEP490_GFA26SE027_FA26SE021_FE_WEB/node_modules/ws'));
const https=require('node:https');
class LocalWebSocket extends Ws {constructor(url,protocols,options){super(url,protocols,{...options,rejectUnauthorized:C.config.verifyTls===true});}}
class LocalHttpClient extends S.HttpClient {
  async send(request){return new Promise((resolve,reject)=>{const url=new URL(request.url);const q=https.request(url,{method:request.method,rejectUnauthorized:C.config.verifyTls===true,headers:request.headers},r=>{let text='';r.on('data',b=>text+=b);r.on('end',()=>resolve(new S.HttpResponse(r.statusCode,r.statusMessage,text)))});q.on('error',reject);q.end(request.content);});}
  getCookieString(){return '';}
}
function hub(path,token){return new S.HubConnectionBuilder().withUrl((C.config.gateway||'https://localhost:5000')+path,{accessTokenFactory:()=>token,transport:S.HttpTransportType.WebSockets,WebSocket:LocalWebSocket,httpClient:new LocalHttpClient()}).configureLogging(S.LogLevel.None).build();}
const wait=ms=>new Promise(r=>setTimeout(r,ms));
let context;
const hubs=[];
async function ready(){
  if(context)return context;
  const sender=await C.business(),receiver=await C.login('receiver');
  const access=await C.request('GET','/iam/api/accounts/me/company-access',undefined,receiver.token);C.requireThat(access.status===200&&access.json?.scopeId,'Receiver company access failed');receiver.companyId=access.json.scopeId;
  const list=await C.request('GET','/b2b-networking/api/companies/'+sender.companyId+'/b2b/connections?page=1&pageSize=100&messaging=true',undefined,sender.token);
  C.requireThat(list.status===200,'Cannot read sender connections');
  const connection=list.json?.items?.find(x=>x.status==='CONNECTED'&&[x.companyAId,x.companyBId].includes(receiver.companyId));
  if(!connection)C.blocked('Need an existing connected pair between the two demo business fixtures; no invitation is sent automatically');
  const response=await C.request('GET','/b2b-networking/api/companies/'+sender.companyId+'/b2b/connections/'+connection.connectionId+'/conversation',undefined,sender.token);
  if(response.status!==200||!response.json?.conversationId)C.blocked('No existing test conversation; create it through the normal app flow');
  const conversationId=response.json.conversationId;
  const read=await C.request('GET','/b2b-networking/api/companies/'+receiver.companyId+'/b2b/conversations/'+conversationId,undefined,receiver.token);
  C.requireThat(read.status===200,'Receiver positive access control failed');
  const chat=hub('/b2b-networking/hubs/b2b-messages',receiver.token);hubs.push(chat);
  const events=new Map();chat.on('MessageSent',m=>events.set(m.messageId,{at:performance.now(),payload:m}));
  await chat.start();await chat.invoke('Subscribe',conversationId);
  context={sender,receiver,conversationId,chat,events};return context;
}
async function send(ctx,i){const start=performance.now();const r=await C.request('POST','/b2b-networking/api/companies/'+ctx.sender.companyId+'/b2b/conversations/'+ctx.conversationId+'/messages',{messageType:'TEXT',content:'[ACCEPTANCE '+C.runId+'] realtime latency sample '+i},ctx.sender.token);C.requireThat(r.status===201&&r.json?.messageId,'Test message failed, HTTP '+r.status);return {id:r.json.messageId,start,httpDurationMs:r.durationMs};}
async function event(ctx,sent,timeout=15000){const end=performance.now()+timeout;while(performance.now()<end){const found=ctx.events.get(sent.id);if(found)return found;await wait(30);}throw new Error('No correlated MessageSent event for created message within '+timeout+'ms');}
(async()=>{
  await C.test('RT-03','realtime','Anonymous SignalR negotiation is denied',async()=>{for(const p of ['/b2b-networking/hubs/b2b-messages/negotiate?negotiateVersion=1','/notification/hubs/notifications/negotiate?negotiateVersion=1']){const r=await C.request('POST',p);C.requireThat([401,403].includes(r.status),'Anonymous negotiation not denied at '+p+' HTTP '+r.status);}return {hubsChecked:2};});
  await C.test('RT-01','realtime','Correlated message delivery between two authenticated businesses over WebSockets',async()=>{
    const ctx=await ready();const samples=[];
    for(let i=1;i<=3;i++){const sent=await send(ctx,i),received=await event(ctx,sent);C.requireThat(received.payload.conversationId===ctx.conversationId,'Event conversation mismatch');samples.push({messageId:sent.id,httpDurationMs:Math.round(sent.httpDurationMs),sendToEventMs:Math.round(received.at-sent.start)});}
    const values=samples.map(x=>x.sendToEventMs).sort((a,b)=>a-b);const threshold=C.config.realtime?.maxLatencyMs;
    if(threshold)C.requireThat(values.at(-1)<threshold,'Configured realtime acceptance threshold exceeded');
    return {transport:'WebSockets',samples,averageMs:values.reduce((a,b)=>a+b,0)/values.length,maxMs:values.at(-1),acceptanceThresholdMs:threshold||null,note:'Delivery asserted; latency measured from HTTP send start to matching event, one process monotonic clock. No numeric realtime SLA was supplied.'};
  });
  await C.test('RT-02','realtime','NotificationCreated metadata arrives for the receiver account',async()=>{
    const ctx=await ready(),notification=hub('/notification/hubs/notifications',ctx.receiver.token);hubs.push(notification);const notices=[];notification.on('NotificationCreated',n=>notices.push({payload:n,at:performance.now()}));
    await notification.start();const sent=await send(ctx,'notification');await event(ctx,sent);const until=performance.now()+20000;
    while(!notices.length&&performance.now()<until)await wait(100);
    C.requireThat(notices.length>0,'No NotificationCreated event during the test window; check B2B notification dispatcher and delivery configuration');
    const inbox=await C.request('GET','/notification/api/notifications/me?page=1&pageSize=100',undefined,ctx.receiver.token);
    C.requireThat(inbox.status===200 && Array.isArray(inbox.json?.items),'Receiver inbox control failed');
    const hit=notices.find(n=>inbox.json.items.some(x=>x.notificationId===n.payload.notificationId));C.requireThat(hit,'Realtime notification not found in the authorized receiver inbox');
    return {notificationId:hit.payload.notificationId,observedAfterSendMs:Math.round(hit.at-sent.start),note:'Receiver-account/inbox correlation verified; unrelated concurrent events cannot prove causal linkage to this test message unless its context is also inspected.'};
  });
  await C.test('RT-04','realtime','Receiver reconnects and fetches a message sent while disconnected',async()=>{
    const ctx=await ready();await ctx.chat.stop();const sent=await send(ctx,'offline');await ctx.chat.start();await ctx.chat.invoke('Subscribe',ctx.conversationId);
    const r=await C.request('GET','/b2b-networking/api/companies/'+ctx.receiver.companyId+'/b2b/conversations/'+ctx.conversationId+'/messages?page=1&pageSize=100',undefined,ctx.receiver.token);
    C.requireThat(r.status===200&&r.json?.items?.some(m=>m.messageId===sent.id),'Offline message not recoverable by receiver');return {messageId:sent.id,status:r.status,note:'REST catch-up after reconnect, not replay of old WebSocket events'};
  });
  for(const h of hubs)await h.stop().catch(()=>{});await C.closeSessions();
})().catch(async e=>{console.error(e.message);for(const h of hubs)await h.stop().catch(()=>{});await C.closeSessions();process.exitCode=1;});

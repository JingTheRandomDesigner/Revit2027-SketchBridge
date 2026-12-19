"""Run with Python 3 after building tests/Mock.csproj in Release mode."""
import json, subprocess, pathlib, xml.etree.ElementTree as ET
root=pathlib.Path(__file__).resolve().parent.parent
mock=root/'tests/bin/Release/net10.0/TestOnly.dll'
live=root/'bin/SketchMcp.dll'
def run(dll,*args,data=""):
    return subprocess.run(['dotnet',str(dll),*args],input=data,capture_output=True,text=True,check=True).stdout
manifest=ET.fromstring(run(live,'--manifest'))
assert manifest.findtext('AddIn/FullClassName')=='SketchBridge.Toggle'
assert '&' in manifest.findtext('AddIn/Assembly')
requests=[]
def send(method,**params):
    requests.append(dict(jsonrpc='2.0',id=len(requests),method=method,params=params))
send('initialize',protocolVersion='2025-11-25')
requests.append(dict(jsonrpc='2.0',method='notifications/initialized'))
send('tools/list')
send('ping')
send('tools/call',name='create_wall',arguments={'height_mm':-1})
send('tools/call',name='delete_elements',arguments={})
send('tools/call',name='inspect_model',arguments={'unwanted':1})
send('bad-method')
def exchange(dll):
    data=''.join(json.dumps(m)+'\n' for m in requests)
    lines=[json.loads(x) for x in run(dll,data=data).splitlines()]
    assert [r['id'] for r in lines]==[m['id'] for m in requests if 'id' in m]
    return {r['id']:r for r in lines}
r=exchange(live)
assert r[0]['result']['protocolVersion']=='2025-11-25'
assert {x['name'] for x in r[2]['result']['tools']}=={'inspect_model','create_wall','set_test_height','create_sketch_shell'}
assert r[3]['result']=={}
assert all(r[i]['result']['isError'] for i in (4,5,6))
assert r[7]['error']['code']==-32601
send('tools/call',name='inspect_model',arguments={})
send('tools/call',name='create_wall',arguments=dict(length_mm=6000,height_mm=3000,target_thickness_mm=200))
send('tools/call',name='create_sketch_shell',arguments=dict(west_width_mm=5950,projection_mm=1500))
send('tools/call',name='set_test_height',arguments=dict(wall_id=5,height_mm=3500))
send('tools/call',name='create_sketch_shell',arguments=dict(west_width_mm=5950,projection_mm=150))
r=exchange(mock)
for n in (8,9,10,11):
    content=json.loads(r[n]['result']['content'][0]['text'])
    assert content['testOnly'] and content['request']==requests[n]['params']
    assert r[n]['result']['isError']==(n==11)
assert r[12]['result']['isError']
print("PASS: manifest XML, MCP negotiation, discovery, notification, ping, invalid methods/arguments, mock command routing, success and failure replies.")

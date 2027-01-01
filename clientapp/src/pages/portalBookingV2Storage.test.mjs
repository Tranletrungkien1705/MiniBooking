import test from 'node:test';
import assert from 'node:assert/strict';
import { tryMarkPortalUnresolved } from './portalBookingV2.mjs';
import { PORTAL_HOLD_KEY, portalUnresolved, clearPortalUnresolved } from './portalBookingIntent.mjs';

test('missing/denied storage cannot approve dispatch',()=>{
  clearPortalUnresolved();
  assert.equal(tryMarkPortalUnresolved(undefined),false);
  assert.equal(tryMarkPortalUnresolved({getItem(){throw new Error('denied');}}),false);
  assert.equal(tryMarkPortalUnresolved({getItem:()=>null,setItem(){throw new Error('quota');}}),false);
  assert.equal(portalUnresolved(),false);
});
test('silent writes, wrong readback, and partial write/read failure hold',()=>{
  clearPortalUnresolved();
  for(const actual of [null,'0','other']){
    let written=false;
    const store={getItem:()=>written?actual:null,setItem(key,value){assert.equal(key,PORTAL_HOLD_KEY);assert.equal(value,'1');written=true;}};
    assert.equal(tryMarkPortalUnresolved(store),false);
    assert.equal(portalUnresolved(),false);
  }
  let wrote=false;
  assert.equal(tryMarkPortalUnresolved({getItem(){if(wrote)throw Error('blocked');return null;},setItem(){wrote=true;}}),false);
  assert.equal(wrote,true);
  assert.equal(portalUnresolved(),false);
});
test('prior generic bit or unexpected marker never permits another dispatch',()=>{
  clearPortalUnresolved();
  for(const actual of ['1','0','unknown']){
    let writes=0;
    assert.equal(tryMarkPortalUnresolved({getItem:()=>actual,setItem(){writes++;}}),false);
    assert.equal(writes,0);
  }
});
test('only exact synchronous 1 write+readback approves once, persists no other data',()=>{
  const values=new Map(),writes=[];
  const store={getItem:key=>values.get(key)??null,setItem(key,value){writes.push([key,value]);values.set(key,value);},
    removeItem:key=>values.delete(key)};
  clearPortalUnresolved(store);
  assert.equal(tryMarkPortalUnresolved(store),true);
  assert.equal(portalUnresolved(),true);
  assert.deepEqual(writes,[[PORTAL_HOLD_KEY,'1']]);
  assert.equal(tryMarkPortalUnresolved(store),false);
  assert.deepEqual([...values],[[PORTAL_HOLD_KEY,'1']]);
  clearPortalUnresolved(store);
  assert.equal(values.size,0);
});
